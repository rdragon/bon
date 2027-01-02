using System.Buffers.Binary;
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
    /// Numbers from here on are written as the byte <see cref="NineBytes"/> and then the eight bytes of the number.
    /// </summary>
    private const ulong MinNineByteNumber = 1UL << 36;

    private const byte NineBytes = 0b1111_0000;

    /// <summary>
    /// How to write a number below <see cref="MinNineByteNumber"/>, by the position of its highest bit that is set.
    /// The high byte contains the bits at the start of the first byte that determine the length.
    /// The low byte contains the number of bits that are written after the first byte.
    /// The entries for larger numbers are not used. They only make the length 64, so that the JIT compiler can omit the bounds check.
    /// </summary>
    private static ReadOnlySpan<ushort> Formats =>
    [
        0, 0, 0, 0, 0, 0, 0,
        0x8008, 0x8008, 0x8008, 0x8008, 0x8008, 0x8008, 0x8008,
        0xC010, 0xC010, 0xC010, 0xC010, 0xC010, 0xC010, 0xC010,
        0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020, 0xE020,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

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
        if (number < MinNineByteNumber)
        {
            // The size is looked up, because the processor often cannot predict the size of the next number. Using branches instead
            // would be faster if most numbers have the same size.
            uint format = Formats[BitOperations.Log2(number)];
            writer.WriteLowestBytes(Encode(number, format), GetSize(format));
        }
        else
        {
            WriteNineBytes(writer, number);
        }
    }

    // This is a separate method, because otherwise WriteLargeNumber would have to save registers for every number.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WriteNineBytes(BonWriter writer, ulong number)
    {
        writer.Write(NineBytes);
        writer.Write(number);
    }

    /// <summary>
    /// Returns the bytes of a number below <see cref="MinNineByteNumber"/>, given its format from <see cref="Formats"/>.
    /// The first byte contains the highest bits of the number and the next bytes the other bits.
    /// Only the lowest <see cref="GetSize"/> bytes are part of the output. The bytes after that can have any value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Encode(ulong number, uint format) => (number << 8) | (number >> (byte)format) | (format >> 8);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetSize(uint format) => 1 + ((byte)format >>> 3);

    /// <summary>
    /// Writes the same bytes as <see cref="Write(BonWriter, ulong?)"/> (for an unsigned type) or <see cref="WriteSigned"/> (for a signed
    /// type) for each of the numbers.
    /// </summary>
    /// <remarks>
    /// This is more than twice as fast as calling those methods if the processor cannot predict which numbers are null and which size they
    /// have. There are no branches for that, except for numbers of nine bytes, and the position in the buffer is a local variable.
    /// Calling those methods would be faster if almost all numbers take up one byte and almost none are null, or if almost all are null.
    /// It would usually also be faster for a collection with only one or two elements.
    /// </remarks>
    internal static void WriteNullableNumbers<T>(BonWriter writer, ReadOnlySpan<T?> numbers)
        where T : struct, INumber<T>, IMinMaxValue<T>
    {
        // A part always fits in the initial buffer of the writer.
        const int MaxPartLength = 256;
        const int MaxSize = 9;

        while (numbers.Length > 0)
        {
            var part = numbers[..Math.Min(numbers.Length, MaxPartLength)];
            numbers = numbers[part.Length..];
            var bytes = writer.Take(part.Length * MaxSize);
            var count = 0;

            foreach (var element in part)
            {
                var value = element.GetValueOrDefault();
                var nullMask = NullableHelper.GetNullMask(element);

                var number = T.MinValue == T.Zero ? ulong.CreateTruncating(value) : ConvertToUnsigned(long.CreateTruncating(value));

                // Null must take up a single byte. Without the mask the number could be nonzero if another thread changes the element at
                // the same time, and then the rest of the message could not be read.
                number &= ~nullMask;

                if (number >= MinNineByteNumber)
                {
                    bytes[count] = NineBytes;
                    BinaryPrimitives.WriteUInt64LittleEndian(bytes[(count + 1)..], number);
                    count += MaxSize;
                    continue;
                }

                var format = Formats[BitOperations.Log2(number)] | ((uint)nullMask & (NativeSerializer.NULL << 8));

                BinaryPrimitives.WriteUInt64LittleEndian(bytes[count..], Encode(number, format));
                count += GetSize(format);
            }

            writer.GiveBack(bytes.Length - count);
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

    /// <summary>
    /// How to read a number of one, two, three or five bytes or null, by the highest four bits of the first byte.
    /// The high byte is a mask for the bits of the number in the first byte.
    /// The low byte contains the number of bits that come after the first byte.
    /// </summary>
    private static ReadOnlySpan<ushort> ReadFormats =>
    [
        0x7F00, 0x7F00, 0x7F00, 0x7F00, 0x7F00, 0x7F00, 0x7F00, 0x7F00,
        0x3F08, 0x3F08, 0x3F08, 0x3F08,
        0x1F10, 0x1F10,
        0x0F20,
        0,
    ];

    /// <summary>
    /// Fills the span with the numbers that <see cref="Read"/> or <see cref="ReadSigned"/> would return, converted to the closest
    /// number that fits in <typeparamref name="T"/>. Is inlined, so that there is separate code for signed and unsigned numbers.
    /// </summary>
    /// <remarks>
    /// This is faster than calling those methods if the processor cannot predict which numbers are null and which size they have, because
    /// there are only branches for numbers of one and nine bytes. Calling those methods would be faster if almost all numbers take up two
    /// bytes, or another fixed size from two to five, and almost none are null, or if almost all are null. The processor then starts with
    /// the next number before it knows the size of the current one.
    /// Without the branch for one byte, unpredictable sizes would be read faster, but numbers that are all small would take twice as long.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void ReadNullableNumbers<T>(BonReader reader, Span<T?> elements, bool isSigned) where T : struct, INumber<T>
    {
        const int MaxSize = 9;

        for (var i = 0; i < elements.Length;)
        {
            var bytes = reader.BufferedBytes;
            var position = 0;

            for (; i < elements.Length && bytes.Length - position >= MaxSize; i++)
            {
                var start = position;
                ulong firstByte = bytes[start];
                ulong number;
                var hasValue = true;

                if (firstByte < 128)
                {
                    number = firstByte;
                    position = start + 1;
                }
                else if (firstByte - NineBytes < NativeSerializer.NULL - NineBytes) // Not a pattern, because that has a branch for null.
                {
                    number = BinaryPrimitives.ReadUInt64LittleEndian(bytes[(start + 1)..]);
                    position = start + MaxSize;
                }
                else
                {
                    // The next number cannot be read before its position is known, so the size must be calculated as fast as possible.
                    // The constant contains the size for each value of the highest four bits. Using ReadFormats for this is slower.
                    position = start + (int)((0x1533_2222_1111_1111UL >> (int)((firstByte >> 2) & 0b11_1100)) & 15);

                    uint format = ReadFormats[(int)(firstByte >> 4)];
                    var otherBitCount = (byte)format;
                    var otherBits = (BinaryPrimitives.ReadUInt64LittleEndian(bytes[start..]) >> 8) & ((1UL << otherBitCount) - 1);
                    number = ((firstByte & (format >> 8)) << otherBitCount) | otherBits; // This is zero for null.
                    hasValue = firstByte != NativeSerializer.NULL;
                }

                NullableHelper.Set(ref elements[i], hasValue, Convert(number));
            }

            reader.SkipBuffered(position);

            // The next number may not be completely in the buffer. Read gets the next block from the stream if needed.
            if (i < elements.Length)
            {
                elements[i++] = Read(reader) is { } number ? Convert(number) : null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        T Convert(ulong number) => isSigned ? T.CreateSaturating(ConvertToSigned(number)) : T.CreateSaturating(number);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long? ReadSigned(BonReader reader) => ConvertToSigned(Read(reader));

    // The ZigZag encoding, see https://protobuf.dev/programming-guides/encoding/.
    private static ulong ConvertToUnsigned(long value) => (ulong)((value << 1) ^ (value >> 63));

    private static long ConvertToSigned(ulong value) => (long)(value >> 1) ^ ((long)(value << 63) >> 63);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long? ConvertToSigned(ulong? value) => value is ulong u ? ConvertToSigned(u) : null;
}
