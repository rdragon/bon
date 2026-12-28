using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization;

/// <summary>
/// Serializes whole numbers as variable-width integers.
/// This class is an alternative to using the method <see cref="BinaryWriter.Write7BitEncodedInt64(long)"/>.
/// 
/// In general the output of this class is a bit less compact as the steps are more coarse. Instead of allowing the output to be of any
/// length between 1 and 9 bytes only the following lengths are possible: 1, 2, 3, 5, 9.
/// 
/// However, in general this class is faster than the Write7BitEncodedInt64 and Read7BitEncodedInt64 methods. This is because
/// the first byte determines the amount of bytes to be read. The Read7BitEncodedInt64 needs to read one byte at a time to determine
/// if the end of the number has been reached.
/// 
/// Also, this class can serialize and deserialize the value null (null is represented by the byte 255).
/// 
/// The <see cref="WriteSigned"/> method can be used to serialize negative numbers in a compact way.
/// </summary>
public static class WholeNumberSerializer
{
    /// <summary>
    /// Writes the value to the stream using 1, 2, 3, 5, or 9 bytes.
    /// </summary>
    public static void Write(BonWriter writer, ulong? value)
    {
        if (value is { } number)
        {
            Write(writer, number);
        }
        else
        {
            writer.Write(NativeSerializer.NULL);
        }
    }

    /// <inheritdoc cref="Write(BonWriter, ulong?)"/>
    public static void Write(BonWriter writer, ulong number)
    {
        // Most numbers are small. This part is inlined, so that they are written as fast as possible.
        if (number < (1 << 7))
        {
            writer.Write((byte)number);
        }
        else
        {
            WriteLargeNumber(writer, number);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WriteLargeNumber(BonWriter writer, ulong number)
    {
        if (number < (1L << 36))
        {
            // The first byte starts with one, two or three bits that are set and contains the highest bits of the number.
            // It is followed by one, two or four bytes that contain the other bits.
            // This is calculated without branches, because the processor often cannot predict the size of the next number.
            var prefixLength = 1 + (number >= (1 << 14) ? 1 : 0) + (number >= (1 << 21) ? 1 : 0);
            var otherBitCount = 4 << prefixLength;
            var firstByte = (byte)(0xFF00 >> prefixLength) | (number >> otherBitCount);
            var otherBits = number & ((1UL << otherBitCount) - 1);
            writer.WriteLowestBytes(firstByte | (otherBits << 8), 1 + otherBitCount / 8);
        }
        else
        {
            writer.Write((byte)(128 | 64 | 32 | 16));
            writer.Write(number);
        }
    }

    /// <summary>
    /// Writes the value to the stream using 1, 2, 3, 5, or 9 bytes.
    /// The ZigZag encoding is used so that negative values take up around the same amount of bytes as positive values.
    /// </summary>
    public static void WriteSigned(BonWriter writer, long? value)
    {
        if (value is { } number)
        {
            Write(writer, ConvertToUnsigned(number));
        }
        else
        {
            writer.Write(NativeSerializer.NULL);
        }
    }

    // This method and the methods that use it are inlined, because returning a nullable number from a method is slow. The processor then
    // has to wait until both parts of it (the number and whether there is one) have been stored.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong? Read(BonReader reader)
    {
        var b = reader.ReadByte();

        // Most numbers are small. This part is inlined, so that they are read as fast as possible.
        return b < 128 ? b : b == NativeSerializer.NULL ? null : ReadLargeNumber(reader, b);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ulong ReadLargeNumber(BonReader reader, byte b)
    {
        return b switch
        {
            < 192 => ((ulong)(b & 127) << 8) | reader.ReadByte(),
            < 224 => ((ulong)(b & 63) << 16) | reader.ReadUInt16(),
            < 240 => ((ulong)(b & 31) << 32) | reader.ReadUInt32(),
            _ => reader.ReadUInt64(),
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long? ReadSigned(BonReader reader) => ConvertToSigned(Read(reader));

    // The ZigZag encoding, see https://protobuf.dev/programming-guides/encoding/.
    private static ulong ConvertToUnsigned(long value) => (ulong)((value << 1) ^ (value >> 63));

    private static long ConvertToSigned(ulong value) => (long)(value >> 1) ^ ((long)(value << 63) >> 63);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long? ConvertToSigned(ulong? value) => value is ulong u ? ConvertToSigned(u) : null;
}
