using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Unicode;

namespace Bon.Serializer.Serialization;

/// <summary>
/// Writes the bytes of a message. The counterpart of <see cref="BonReader"/>.
/// This class is much faster than <see cref="BinaryWriter"/> because it collects the values in a buffer, instead of calling
/// a stream for every value.
/// 
/// If there is a stream, then the buffer is written to the stream when it is full and when <see cref="Flush"/> is called.
/// Without a stream the buffer contains the complete message, see <see cref="ToArray"/> and <see cref="CopyTo"/>.
/// </summary>
public sealed class BonWriter : IDisposable
{
    private const int InitialBufferSize = 4096;

    /// <summary>
    /// A larger buffer is not kept by <see cref="Return"/>, so that a single large message does not cost memory forever.
    /// </summary>
    private const int MaxKeptBufferSize = 1 << 16;

    /// <summary>
    /// The writer that was last created by <see cref="Rent"/> on this thread.
    /// </summary>
    [ThreadStatic]
    private static BonWriter? _threadWriter;

    /// <summary>
    /// Whether <see cref="Rent"/> returned this writer and <see cref="Return"/> was not called yet.
    /// </summary>
    private bool _isRented;

    private Stream? _stream;
    private byte[] _buffer = ArrayPool<byte>.Shared.Rent(InitialBufferSize);

    /// <summary>
    /// The number of bytes in the buffer.
    /// </summary>
    private int _count;

    public BonWriter()
    {
    }

    public BonWriter(Stream stream)
    {
        _stream = stream;
    }

    /// <summary>
    /// Returns a writer that can be used for a single message. Call <see cref="Return"/> afterwards.
    /// Creating a writer takes about as long as writing a small object, so every thread keeps a writer.
    /// If a message is written while writing another message on the same thread, then that message gets a new writer.
    /// </summary>
    internal static BonWriter Rent(Stream? stream = null)
    {
        var writer = _threadWriter;

        if (writer is null || writer._isRented)
        {
            _threadWriter = writer = new BonWriter();
        }

        writer._isRented = true;
        writer._stream = stream;

        return writer;
    }

    /// <summary>
    /// Makes the writer available for the next message. The writer cannot be used anymore by the caller.
    /// This does not have to be called after an exception. The next message then gets a new writer.
    /// </summary>
    /// <remarks>
    /// After an exception the thread keeps the stream and the buffer, however large, until it writes its next message.
    /// Accepted, because this is rare and only costs memory. Calling this method in a finally block would prevent it, but makes
    /// writing an array of 1000 integers about 10% slower. That would be better if writing large messages often fails.
    ///
    /// If a message was written while writing this message, then the thread keeps the writer of that message instead of this one.
    /// The buffer of this writer is then garbage collected instead of returned to the pool, unless it is too large to keep.
    /// Accepted, because this is rare and only costs an allocation of at most 64 KB per message. Preventing it would require an
    /// extra check for every message.
    /// </remarks>
    internal static void Return(BonWriter writer)
    {
        // Otherwise the stream could not be garbage collected.
        writer._stream = null;

        if (writer._buffer.Length > MaxKeptBufferSize)
        {
            // The writer stays rented, so the next message gets a new writer.
            writer.Dispose();
            return;
        }

        writer._count = 0;
        writer._isRented = false;
    }

    /// <summary>
    /// Writes the bytes that are still in the buffer to the stream.
    /// </summary>
    public void Flush()
    {
        if (_count > 0)
        {
            _stream!.Write(_buffer, 0, _count);
            _count = 0;
        }
    }

    /// <summary>
    /// Returns everything that was written. Can only be used if there is no stream.
    /// </summary>
    public byte[] ToArray()
    {
        var bytes = GC.AllocateUninitializedArray<byte>(_count);
        _buffer.AsSpan(0, _count).CopyTo(bytes);

        return bytes;
    }

    /// <summary>
    /// Copies everything that was written to the buffer writer. Can only be used if there is no stream.
    /// </summary>
    internal void CopyTo(IBufferWriter<byte> bufferWriter)
    {
        // Using GetSpan(_count) would be faster for a new ArrayBufferWriter, because its array is then enlarged only once.
        // But it would force a PipeWriter to provide one large block for a large message, instead of its normal small blocks.
        bufferWriter.Write(_buffer.AsSpan(0, _count));
    }

    /// <summary>
    /// Makes the buffer available for other writers. Does not call <see cref="Flush"/>, because this is also called after an exception.
    /// </summary>
    public void Dispose()
    {
        ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = [];
        _count = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write(byte value)
    {
        var buffer = _buffer;
        var count = _count;

        if ((uint)count < (uint)buffer.Length)
        {
            buffer[count] = value;
            _count = count + 1;
        }
        else
        {
            WriteToFullBuffer(value);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void WriteToFullBuffer(byte value)
    {
        MakeRoom(1);
        _buffer[_count++] = value;
    }

    public void Write(bool value) => Write(value ? (byte)1 : (byte)0);
    public void Write(sbyte value) => Write((byte)value);
    public void Write(short value) => BinaryPrimitives.WriteInt16LittleEndian(Take(sizeof(short)), value);
    public void Write(ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(Take(sizeof(ushort)), value);
    public void Write(int value) => BinaryPrimitives.WriteInt32LittleEndian(Take(sizeof(int)), value);
    public void Write(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Take(sizeof(uint)), value);
    public void Write(long value) => BinaryPrimitives.WriteInt64LittleEndian(Take(sizeof(long)), value);
    public void Write(ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(Take(sizeof(ulong)), value);
    public void Write(float value) => BinaryPrimitives.WriteSingleLittleEndian(Take(sizeof(float)), value);
    public void Write(double value) => BinaryPrimitives.WriteDoubleLittleEndian(Take(sizeof(double)), value);

    /// <summary>
    /// Writes the lowest <paramref name="count"/> bytes of the value, at most eight.
    /// This is faster than a loop, because always eight bytes are stored. The next value overwrites the ones that are not needed.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void WriteLowestBytes(ulong value, int count)
    {
        var buffer = _buffer;
        var position = _count;

        if (sizeof(ulong) <= buffer.Length - position)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(position), value);
            _count = position + count;
        }
        else
        {
            WriteLowestBytesToFullBuffer(value, count);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void WriteLowestBytesToFullBuffer(ulong value, int count)
    {
        MakeRoom(sizeof(ulong));
        WriteLowestBytes(value, count);
    }

    /// <summary>
    /// Writes a decimal in the same way as <see cref="BinaryWriter.Write(decimal)"/>.
    /// </summary>
    public void Write(decimal value)
    {
        Span<int> parts = stackalloc int[4];
        decimal.GetBits(value, parts);
        var bytes = Take(sizeof(decimal));

        BinaryPrimitives.WriteInt32LittleEndian(bytes, parts[0]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], parts[1]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[8..], parts[2]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[12..], parts[3]);
    }

    /// <summary>
    /// Writes a string in the same way as <see cref="BinaryWriter.Write(string)"/>.
    /// </summary>
    public void Write(string value)
    {
        // The largest number of characters for which the length always takes up a single byte.
        const int MaxShortLength = 127 / 3;

        if (value.Length <= MaxShortLength)
        {
            EnsureRoom(1 + 3 * value.Length);
            var bytes = _buffer.AsSpan(_count + 1, 3 * value.Length);
            var byteCount = ShortAscii.TryWrite(value, bytes) ? value.Length : Encoding.UTF8.GetBytes(value, bytes);
            _buffer[_count] = (byte)byteCount;
            _count += 1 + byteCount;
        }
        else
        {
            WriteLongString(value);
        }
    }

    private void WriteLongString(string value)
    {
        // A character takes up at most three bytes. For a larger string this would be too much room.
        const int MaxLength = 1 << 14;

        if (value.Length > MaxLength)
        {
            var count = Encoding.UTF8.GetByteCount(value);
            Write7BitEncodedInt(count);
            Encoding.UTF8.GetBytes(value, Take(count));
            return;
        }

        EnsureRoom(5 + 3 * value.Length);

        // The number of bytes comes first, but is not known yet. Most strings are ASCII, which take up one byte per character.
        var expectedSize = Get7BitEncodedSize(value.Length);
        Utf8.FromUtf16(value, _buffer.AsSpan(_count + expectedSize), out _, out var byteCount);
        var size = Get7BitEncodedSize(byteCount);

        if (size != expectedSize)
        {
            _buffer.AsSpan(_count + expectedSize, byteCount).CopyTo(_buffer.AsSpan(_count + size));
        }

        Write7BitEncodedInt(byteCount);
        _count += byteCount;
    }

    /// <summary>
    /// Returns the number of bytes that <see cref="Write7BitEncodedInt"/> writes.
    /// </summary>
    private static int Get7BitEncodedSize(int value) => value < 128 ? 1 : 1 + BitOperations.Log2((uint)value) / 7;

    private void Write7BitEncodedInt(int value)
    {
        for (; value > 127; value >>= 7)
        {
            Write((byte)(value | 128));
        }

        Write((byte)value);
    }

    /// <summary>
    /// Writes numbers of type byte, sbyte, short, ushort, int, uint, long, ulong, float or double, or enum values.
    /// These have the same bytes in the message as in memory, so they can all be copied at once.
    /// </summary>
    public void WriteNumbers<T>(ReadOnlySpan<T> numbers) where T : unmanaged
    {
        if (!BitConverter.IsLittleEndian)
        {
            foreach (var number in numbers)
            {
                var bytes = Take(Unsafe.SizeOf<T>());
                MemoryMarshal.Write(bytes, number);
                bytes.Reverse();
            }

            return;
        }

        // The length of a span of bytes cannot be larger than int.MaxValue, so a large array is written in parts.
        const int MaxPartLength = 1 << 27;

        while (numbers.Length > 0)
        {
            var part = numbers[..Math.Min(numbers.Length, MaxPartLength)];
            Write(MemoryMarshal.AsBytes(part));
            numbers = numbers[part.Length..];
        }
    }

    public void Write(ReadOnlySpan<byte> bytes)
    {
        if (_stream is not null && bytes.Length >= _buffer.Length)
        {
            Flush();
            _stream.Write(bytes);
        }
        else
        {
            bytes.CopyTo(Take(bytes.Length));
        }
    }

    /// <summary>
    /// Returns a part of the buffer. The caller must fill it completely before the next write.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Span<byte> Take(int count)
    {
        EnsureRoom(count);
        var bytes = _buffer.AsSpan(_count, count);
        _count += count;

        return bytes;
    }

    /// <summary>
    /// Gives back the last bytes that <see cref="Take"/> returned. They are then not part of the message.
    /// </summary>
    internal void GiveBack(int count) => _count -= count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureRoom(int count)
    {
        if (count > _buffer.Length - _count)
        {
            MakeRoom(count);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void MakeRoom(int count)
    {
        if (_stream is not null)
        {
            Flush();
        }

        if (count > _buffer.Length - _count)
        {
            var newSize = Math.Max(checked(_count + count), (int)Math.Min(2L * _buffer.Length, Array.MaxLength));
            var newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
            _buffer.AsSpan(0, _count).CopyTo(newBuffer);
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = newBuffer;
        }
    }

    /// <summary>
    /// Called before writing a value of a recursive type, which can be nested arbitrarily deep or even refer to itself.
    /// Throws an exception if the stack is almost full, because a stack overflow cannot be caught and terminates the process.
    /// </summary>
    public static void EnsureSufficientStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new InvalidOperationException("The value is nested too deeply. Perhaps it refers to itself?");
        }
    }
}
