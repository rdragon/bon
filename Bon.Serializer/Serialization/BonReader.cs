using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Bon.Serializer.Serialization;

/// <summary>
/// Reads the bytes of a message.
/// This class is much faster than <see cref="BinaryReader"/> because it reads the values directly from a buffer, instead of
/// calling a stream for every value.
/// 
/// A byte array is used directly as the buffer, and so are the array behind a <see cref="ReadOnlyMemory{T}"/> and the buffer of
/// a <see cref="MemoryStream"/> if they are accessible.
/// Other streams, including classes that derive from <see cref="MemoryStream"/>, are read in blocks. If such a stream supports
/// seeking then more can be read than needed, and <see cref="ReturnUnreadBytes"/> corrects the position afterwards.
/// If not, then never more is read than needed.
/// </summary>
public sealed class BonReader
{
    /// <summary>
    /// The largest size of a block. This is <see cref="MaxTakeCount"/> times a power of two, see <see cref="FillBuffer"/>.
    /// </summary>
    private const int MaxBufferSize = 4096;

    /// <summary>
    /// The number of bytes that can always be taken at once, see <see cref="Take"/>.
    /// </summary>
    private const int MaxTakeCount = 256;

    /// <summary>
    /// The reader that was last created by <see cref="Rent(byte[])"/> on this thread.
    /// </summary>
    [ThreadStatic]
    private static BonReader? _threadReader;

    /// <summary>
    /// Whether <see cref="Rent(byte[])"/> returned this reader and <see cref="Return"/> was not called yet.
    /// </summary>
    private bool _isRented;

    /// <summary>
    /// Null if the message is a byte array or a <see cref="ReadOnlyMemory{T}"/>.
    /// </summary>
    private Stream? _stream;
    private bool _canSeek;
    private byte[] _buffer = [];

    /// <summary>
    /// The index in the buffer of the next byte to read.
    /// </summary>
    private int _position;

    /// <summary>
    /// The index in the buffer of the first byte that does not contain data.
    /// </summary>
    private int _end;

    /// <summary>
    /// The number of elements that the collections that are read from now on can have together, see <see cref="TryClaimElements"/>.
    /// Negative if no collection has been read yet.
    /// </summary>
    private long _unclaimedCount = -1;

    /// <summary>
    /// The largest number of elements that a bucket of a set or dictionary may have, see <see cref="CollisionLimiter"/>.
    /// </summary>
    internal int MaxCollisions { get; set; } = int.MaxValue;

    private BonReader()
    {
    }

    public BonReader(byte[] bytes) => Initialize(bytes);

    public BonReader(Stream stream) => Initialize(stream);

    /// <summary>
    /// Returns a reader that can be used for a single message. Call <see cref="Return"/> afterwards.
    /// The same as <see cref="BonWriter.Rent"/>, but for reading.
    /// </summary>
    internal static BonReader Rent(byte[] bytes)
    {
        var reader = RentNow();
        reader.Initialize(bytes);

        return reader;
    }

    /// <inheritdoc cref="Rent(byte[])"/>
    internal static BonReader Rent(ReadOnlyMemory<byte> bytes)
    {
        var reader = RentNow();
        reader.Initialize(bytes);

        return reader;
    }

    /// <inheritdoc cref="Rent(byte[])"/>
    internal static BonReader Rent(Stream stream)
    {
        var reader = RentNow();
        reader.Initialize(stream);

        return reader;
    }

    private static BonReader RentNow()
    {
        var reader = _threadReader;

        if (reader is null || reader._isRented)
        {
            _threadReader = reader = new BonReader();
        }

        reader._isRented = true;

        return reader;
    }

    /// <summary>
    /// Makes the reader available for the next message. The reader cannot be used anymore by the caller.
    /// This does not have to be called after an exception. The next message then gets a new reader.
    /// </summary>
    internal static void Return(BonReader reader)
    {
        // Otherwise the bytes and the stream could not be garbage collected.
        reader._stream = null;
        reader._buffer = null!;
        reader._isRented = false;
    }

    private void Initialize(byte[] bytes)
    {
        _stream = null;
        _canSeek = true;
        _buffer = bytes;
        _position = 0;
        _end = bytes.Length;
        _unclaimedCount = -1;
    }

    private void Initialize(ReadOnlyMemory<byte> bytes)
    {
        if (!MemoryMarshal.TryGetArray(bytes, out var segment))
        {
            // For example native memory.
            segment = bytes.ToArray();
        }

        _stream = null;
        _canSeek = true;
        _buffer = segment.Array!;
        _position = segment.Offset;
        _end = segment.Offset + segment.Count;
        _unclaimedCount = -1;
    }

    private void Initialize(Stream stream)
    {
        _stream = stream;
        _canSeek = stream.CanSeek;
        _unclaimedCount = -1;

        // A derived class could have other contents than its buffer.
        if (stream.GetType() == typeof(MemoryStream) && stream.Position < stream.Length && ((MemoryStream)stream).TryGetBuffer(out var segment))
        {
            _buffer = segment.Array!;
            _position = segment.Offset + (int)stream.Position;
            _end = segment.Offset + segment.Count;
            stream.Position = stream.Length;
        }
        else
        {
            _buffer = new byte[MaxTakeCount];
            _position = 0;
            _end = 0;
        }
    }

    private int BufferedCount => _end - _position;

    /// <summary>
    /// The next bytes that are in the buffer. There can be more bytes in the stream. Always empty if the stream does not support seeking.
    /// They are only valid until the next read. Call <see cref="SkipBuffered"/> to go to the first byte that was not used.
    /// </summary>
    internal ReadOnlySpan<byte> BufferedBytes => _buffer.AsSpan(_position, BufferedCount);

    /// <summary>
    /// Skips bytes of <see cref="BufferedBytes"/>.
    /// </summary>
    internal void SkipBuffered(int count) => _position += count;

    /// <summary>
    /// The number of bytes that have not been read yet. Null if the stream does not support seeking.
    /// </summary>
    public long? RemainingCount =>
        _stream is null ? BufferedCount :
        _canSeek ? BufferedCount + _stream.Length - _stream.Position :
        null;

    /// <summary>
    /// Returns false if there are certainly fewer than <paramref name="count"/> bytes left.
    /// </summary>
    public bool CanRead(long count) => count <= BufferedCount || !(RemainingCount < count);

    /// <summary>
    /// Called before a collection is read. Returns false if the message certainly does not contain that many elements.
    /// Every element, also one inside another element, starts at its own byte. So all collections in a message together never have more
    /// elements than there are bytes after the first count.
    /// </summary>
    // It is not enough to compare each count with the number of remaining bytes. If a type contains a collection of itself, then every level
    // could claim all remaining bytes, and a message of 1 MB could allocate gigabytes.
    internal bool TryClaimElements(int count)
    {
        if (_unclaimedCount < 0)
        {
            _unclaimedCount = RemainingCount ?? long.MaxValue;
        }

        if (count > _unclaimedCount)
        {
            return false;
        }

        _unclaimedCount -= count;
        return true;
    }

    /// <summary>
    /// Moves the position of the stream to the first byte that was not read by this reader.
    /// </summary>
    public void ReturnUnreadBytes()
    {
        if (BufferedCount > 0)
        {
            // Unlike the setter of Position, this does not always clear the buffer of a FileStream.
            _stream?.Seek(-BufferedCount, SeekOrigin.Current);
            _position = _end;
        }
    }

    /// <summary>
    /// Skips the provided bytes if they are the next bytes.
    /// Returns false if they are not, or if the next bytes are not in the buffer yet. Nothing is skipped then.
    /// </summary>
    internal bool TrySkip(ReadOnlySpan<byte> bytes)
    {
        if (!_buffer.AsSpan(_position, BufferedCount).StartsWith(bytes))
        {
            return false;
        }

        _position += bytes.Length;
        return true;
    }

    // Without the attribute this method is not always inlined, which makes for example reading an array of structs 10% slower.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte ReadByte()
    {
        return _position < _end ? _buffer[_position++] : ReadByteFromStream();
    }

    private byte ReadByteFromStream()
    {
        if (_canSeek)
        {
            FillBuffer(1);
            return _buffer[_position++];
        }

        // This is faster than using the buffer for a single byte.
        var value = _stream!.ReadByte();

        if (value < 0)
        {
            ThrowEndOfStream();
        }

        return (byte)value;
    }

    public sbyte ReadSByte() => (sbyte)ReadByte();
    public short ReadInt16() => BinaryPrimitives.ReadInt16LittleEndian(Take(sizeof(short)));
    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(sizeof(ushort)));
    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(sizeof(int)));
    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(sizeof(uint)));
    public long ReadInt64() => BinaryPrimitives.ReadInt64LittleEndian(Take(sizeof(long)));
    public ulong ReadUInt64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(sizeof(ulong)));
    public float ReadSingle() => BinaryPrimitives.ReadSingleLittleEndian(Take(sizeof(float)));
    public double ReadDouble() => BinaryPrimitives.ReadDoubleLittleEndian(Take(sizeof(double)));

    /// <summary>
    /// Reads a decimal that was written by <see cref="BinaryWriter.Write(decimal)"/>.
    /// </summary>
    public decimal ReadDecimal()
    {
        var bytes = Take(sizeof(decimal));
        var flags = BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]);
        var scale = (byte)(flags >> 16);

        if (scale > 28)
        {
            ThrowInvalidDecimal(scale);
        }

        // The other bits of the flags are ignored, so a corrupt decimal can be read without an error. Checking them adds little,
        // because damage to the rest of the decimal usually gives another valid decimal, which cannot be detected either.
        return new decimal(
            BinaryPrimitives.ReadInt32LittleEndian(bytes),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]),
            isNegative: flags < 0,
            scale);
    }

    private static void ThrowInvalidDecimal(byte scale) =>
        throw new DeserializationFailedException($"Invalid decimal. It has {scale} decimal places, but the maximum is 28.");

    /// <summary>
    /// Reads a string that was written by <see cref="BinaryWriter.Write(string)"/>.
    /// </summary>
    public string ReadString()
    {
        var length = Read7BitEncodedInt();

        if (length < 128)
        {
            var shortBytes = Take(length);

            return ShortAscii.TryRead(shortBytes) ?? ConvertShortText(shortBytes);
        }

        var bytes = ReadSpan(length);

        // Most strings are ASCII. Latin1 gives the same result for these strings and is faster.
        return (Ascii.IsValid(bytes) ? Encoding.Latin1 : Encoding.UTF8).GetString(bytes);
    }

    /// <summary>
    /// Does the same as <see cref="Encoding.GetString(ReadOnlySpan{byte})"/>, but that method is slower,
    /// because it reads the bytes twice. The first time is to determine the length of the string.
    /// </summary>
    private static string ConvertShortText(ReadOnlySpan<byte> bytes)
    {
        // There are never more characters than bytes.
        Span<char> text = stackalloc char[128];

        return new string(text[..Encoding.UTF8.GetChars(bytes, text)]);
    }

    /// <summary>
    /// Skips the bytes that <see cref="ReadString"/> would read.
    /// </summary>
    internal void SkipString() => Skip(Read7BitEncodedInt());

    private int Read7BitEncodedInt()
    {
        var b = ReadByte();

        return b < 128 ? b : ReadLarge7BitEncodedInt(b);
    }

    private int ReadLarge7BitEncodedInt(byte b)
    {
        // Five bytes can contain a number that does not fit in an int.
        long result = b & 127;

        for (var shift = 7; shift < 35; shift += 7)
        {
            b = ReadByte();
            result |= (long)(b & 127) << shift;

            if (b < 128)
            {
                return result <= int.MaxValue ? (int)result : throw new DeserializationFailedException($"Invalid string length {result}.");
            }
        }

        throw new DeserializationFailedException("Invalid string length.");
    }

    /// <summary>
    /// Reads an array of numbers of type byte, sbyte, short, ushort, int, uint, long, ulong, float or double, or of enum values.
    /// These have the same bytes in the message as in memory, so they can all be copied at once.
    /// </summary>
    public T[] ReadNumberArray<T>(int count) where T : unmanaged
    {
        EnsureCanRead<T>(count);
        var array = GC.AllocateUninitializedArray<T>(count);
        ReadNumbers<T>(array);

        return array;
    }

    /// <summary>
    /// The same as <see cref="ReadNumberArray{T}"/>, but returns a list.
    /// </summary>
    public List<T> ReadNumberList<T>(int count) where T : unmanaged
    {
        EnsureCanRead<T>(count);
        var list = new List<T>(count);
        CollectionsMarshal.SetCount(list, count);
        ReadNumbers(CollectionsMarshal.AsSpan(list));

        return list;
    }

    /// <summary>
    /// Throws an exception if there are certainly not enough bytes left for the numbers.
    /// Called before memory is allocated for them, because the count can come from corrupt or malicious data.
    /// </summary>
    internal void EnsureCanRead<T>(int count)
    {
        if (!CanRead((long)count * Unsafe.SizeOf<T>()))
        {
            ThrowEndOfStream();
        }
    }

    /// <summary>
    /// Reads as many numbers as fit in the span. See <see cref="ReadNumberArray{T}"/>.
    /// </summary>
    internal void ReadNumbers<T>(Span<T> numbers) where T : unmanaged
    {
        // The length of a span of bytes cannot be larger than int.MaxValue, so a large array is read in parts.
        const int MaxPartLength = 1 << 27;

        while (numbers.Length > 0)
        {
            var part = numbers[..Math.Min(numbers.Length, MaxPartLength)];
            var bytes = MemoryMarshal.AsBytes(part);
            ReadExactly(bytes);
            numbers = numbers[part.Length..];

            if (!BitConverter.IsLittleEndian)
            {
                // Reverses the bytes of each number.
                bytes.Reverse();
                part.Reverse();
            }
        }
    }

    private void ReadExactly(Span<byte> bytes)
    {
        var bufferedCount = Math.Min(bytes.Length, BufferedCount);
        _buffer.AsSpan(_position, bufferedCount).CopyTo(bytes);
        _position += bufferedCount;

        if (bufferedCount < bytes.Length)
        {
            if (_stream is null)
            {
                ThrowEndOfStream();
            }

            _stream.ReadExactly(bytes[bufferedCount..]);
        }
    }

    /// <summary>
    /// Returns the next bytes. They are only valid until the next read.
    /// The count cannot be larger than both <see cref="MaxTakeCount"/> and the size of the buffer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> Take(int count)
    {
        if (count > BufferedCount)
        {
            FillBuffer(count);
        }

        var bytes = new ReadOnlySpan<byte>(_buffer, _position, count);
        _position += count;

        return bytes;
    }

    /// <summary>
    /// Returns the next bytes. They are only valid until the next read.
    /// Unlike <see cref="Take"/> this allows any count. Nothing is allocated if the bytes fit in the buffer.
    /// </summary>
    // The buffer of a stream is small, so a large header or a long string from a stream is first copied to a new array. Renting that array
    // from a pool would avoid the allocation, but is not done because the caller would then have to return it.
    internal ReadOnlySpan<byte> ReadSpan(int count) => count <= _buffer.Length ? Take(count) : ReadNumberArray<byte>(count);

    /// <summary>
    /// Skips the next bytes.
    /// </summary>
    internal void Skip(long count)
    {
        while (count > 0)
        {
            count -= Take((int)Math.Min(count, MaxTakeCount)).Length;
        }
    }

    /// <summary>
    /// Makes sure that the buffer contains at least <paramref name="count"/> unread bytes.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void FillBuffer(int count)
    {
        if (!_canSeek)
        {
            // The buffer is empty, because never more is read than needed.
            _stream!.ReadExactly(_buffer.AsSpan(0, count));
            _position = 0;
            _end = count;
            return;
        }

        // This always throws if the buffer belongs to the caller, so below we never write to such a buffer.
        if (!CanRead(count))
        {
            ThrowEndOfStream();
        }

        var bufferedCount = BufferedCount;
        var oldBuffer = _buffer;

        // The first block is small and every next block is twice as large, because a stream can contain many small messages.
        // The bytes after a message are read again for the next message, so there should not be many more of them than bytes in the message.
        if (_end > 0 && _buffer.Length < MaxBufferSize)
        {
            _buffer = new byte[2 * _buffer.Length];
        }

        oldBuffer.AsSpan(_position, bufferedCount).CopyTo(_buffer);
        _position = 0;
        _end = bufferedCount;

        _end += _stream!.ReadAtLeast(_buffer.AsSpan(_end), count - _end);
    }

    [DoesNotReturn]
    private static void ThrowEndOfStream() => throw new EndOfStreamException("Unable to read beyond the end of the stream.");

    /// <summary>
    /// Called before reading a value of a recursive type, which can be nested arbitrarily deep.
    /// Throws an exception if the stack is almost full, because a stack overflow cannot be caught and terminates the process.
    /// </summary>
    public static void EnsureSufficientStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new DeserializationFailedException("The data is nested too deeply.");
        }
    }
}
