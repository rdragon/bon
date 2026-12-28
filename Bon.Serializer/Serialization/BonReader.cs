using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization;

/// <summary>
/// Reads the bytes of a message.
/// This class is much faster than <see cref="BinaryReader"/> because it reads the values directly from a buffer, instead of
/// calling a stream for every value.
/// 
/// A byte array or <see cref="MemoryStream"/> is used directly as the buffer. Other streams are read in blocks. If such a stream
/// supports seeking then more can be read than needed, and <see cref="ReturnUnreadBytes"/> corrects the position afterwards.
/// If not, then never more is read than needed.
/// </summary>
public sealed class BonReader
{
    /// <summary>
    /// The largest value that is read using <see cref="Take"/>, except for strings, is a decimal.
    /// </summary>
    private const int MinBufferSize = 16;
    private const int MaxBufferSize = 4096;

    private readonly Stream _stream;
    private readonly byte[] _buffer;

    /// <summary>
    /// The index in the buffer of the next byte to read.
    /// </summary>
    private int _position;

    /// <summary>
    /// The index in the buffer of the first byte that does not contain data.
    /// </summary>
    private int _end;

    public BonReader(byte[] bytes)
    {
        _stream = Stream.Null;
        _buffer = bytes;
        _end = bytes.Length;
    }

    public BonReader(Stream stream)
    {
        _stream = stream;

        if (!stream.CanSeek)
        {
            _buffer = new byte[MaxBufferSize];
            return;
        }

        var remaining = stream.Length - stream.Position;

        // A derived class could have other contents than its buffer.
        if (remaining > 0 && stream.GetType() == typeof(MemoryStream) && ((MemoryStream)stream).TryGetBuffer(out var segment))
        {
            _buffer = segment.Array!;
            _position = segment.Offset + (int)stream.Position;
            _end = segment.Offset + segment.Count;
            stream.Position = stream.Length;
        }
        else
        {
            _buffer = new byte[Math.Clamp(remaining, MinBufferSize, MaxBufferSize)];
        }
    }

    private int BufferedCount => _end - _position;

    /// <summary>
    /// The number of bytes that have not been read yet. Null if the stream does not support seeking.
    /// </summary>
    public long? RemainingCount => _stream.CanSeek ? BufferedCount + _stream.Length - _stream.Position : null;

    /// <summary>
    /// Returns false if there are certainly fewer than <paramref name="count"/> bytes left.
    /// </summary>
    public bool CanRead(int count) => count <= BufferedCount || !(RemainingCount < count);

    /// <summary>
    /// Moves the position of the stream to the first byte that was not read by this reader.
    /// </summary>
    public void ReturnUnreadBytes()
    {
        if (BufferedCount > 0)
        {
            _stream.Position -= BufferedCount;
            _position = _end;
        }
    }

    public byte ReadByte()
    {
        if (_position == _end)
        {
            FillBuffer(1);
        }

        return _buffer[_position++];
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
    public decimal ReadDecimal() => new([ReadInt32(), ReadInt32(), ReadInt32(), ReadInt32()]);

    /// <summary>
    /// Reads a string that was written by <see cref="BinaryWriter.Write(string)"/>.
    /// </summary>
    public string ReadString()
    {
        var length = Read7BitEncodedInt();

        return Encoding.UTF8.GetString(length <= _buffer.Length ? Take(length) : ReadBytes(length));
    }

    private int Read7BitEncodedInt()
    {
        var result = 0;

        for (var shift = 0; shift < 35; shift += 7)
        {
            var b = ReadByte();
            result |= (b & 127) << shift;

            if (b < 128)
            {
                return result >= 0 ? result : throw new DeserializationFailedException($"Invalid string length {result}.");
            }
        }

        throw new DeserializationFailedException("Invalid string length.");
    }

    public byte[] ReadBytes(int count)
    {
        if (!CanRead(count))
        {
            ThrowEndOfStream();
        }

        var bytes = new byte[count];
        var bufferedCount = Math.Min(count, BufferedCount);
        _buffer.AsSpan(_position, bufferedCount).CopyTo(bytes);
        _position += bufferedCount;
        _stream.ReadExactly(bytes.AsSpan(bufferedCount));

        return bytes;
    }

    /// <summary>
    /// Returns the next bytes. They are only valid until the next read.
    /// The count cannot be larger than the size of the buffer, unless that many bytes do not exist.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ReadOnlySpan<byte> Take(int count)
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
    /// Makes sure that the buffer contains at least <paramref name="count"/> unread bytes.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void FillBuffer(int count)
    {
        // This always throws if the buffer belongs to the caller, so below we never write to such a buffer.
        if (!CanRead(count))
        {
            ThrowEndOfStream();
        }

        var bufferedCount = BufferedCount;
        _buffer.AsSpan(_position, bufferedCount).CopyTo(_buffer);
        _position = 0;
        _end = bufferedCount;

        var maxEnd = _stream.CanSeek ? _buffer.Length : count;
        _end += _stream.ReadAtLeast(_buffer.AsSpan(_end, maxEnd - _end), count - _end);
    }

    private static void ThrowEndOfStream() => throw new EndOfStreamException("Unable to read beyond the end of the stream.");
}
