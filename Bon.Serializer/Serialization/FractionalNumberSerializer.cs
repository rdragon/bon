using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization
{
    public static class FractionalNumberSerializer
    {
        private const byte ZERO = 0;
        private const byte FLOAT = 253;
        private const byte DOUBLE = 252;

        /// <summary>
        /// The largest number of bytes that a number takes up.
        /// </summary>
        private const int MaxSize = 1 + sizeof(double);

        public static void Write(BonWriter writer, double? value)
        {
            if (value is not { } number)
            {
                writer.Write(NativeSerializer.NULL);
            }
            else if (BitConverter.DoubleToInt64Bits(number) == 0) // Positive zero only, negative zero keeps its sign.
            {
                writer.Write(ZERO);
            }
            else
            {
                writer.Write(DOUBLE);
                writer.Write(number);
            }
        }

        public static void Write(BonWriter writer, float? value)
        {
            if (value is not { } number)
            {
                writer.Write(NativeSerializer.NULL);
            }
            else if (BitConverter.SingleToInt32Bits(number) == 0) // Positive zero only, negative zero keeps its sign.
            {
                writer.Write(ZERO);
            }
            else
            {
                writer.Write(FLOAT);
                writer.Write(number);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)] // See WholeNumberSerializer.Read.
        public static double? Read(BonReader reader)
        {
            return reader.ReadByte() switch
            {
                ZERO => 0,
                FLOAT => reader.ReadSingle(),
                DOUBLE => reader.ReadDouble(),
                _ => null
            };
        }

        /// <summary>
        /// Writes the same bytes as the other methods for each of the numbers, which must be of type float or double.
        /// </summary>
        /// <remarks>
        /// There are no branches for null and zero, because the processor often cannot predict them.
        /// Calling those methods for each number would be faster if almost all numbers are null or almost all are zero.
        /// It would usually also be faster for a collection with only one or two elements.
        /// </remarks>
        internal static void WriteNullableNumbers<T>(BonWriter writer, ReadOnlySpan<T?> numbers) where T : struct
        {
            // A part always fits in the initial buffer of the writer.
            const int MaxPartLength = 256;
            var type = typeof(T) == typeof(float) ? FLOAT : DOUBLE;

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

                    var bits = typeof(T) == typeof(float)
                        ? BitConverter.SingleToUInt32Bits((float)(object)value)
                        : BitConverter.DoubleToUInt64Bits((double)(object)value);

                    // Null must take up a single byte. Without the mask the number could be nonzero if another thread changes the element at
                    // the same time, and then the rest of the message could not be read.
                    bits &= ~nullMask;

                    // Always eight bytes are stored after the first byte. The next number overwrites the ones that are not needed.
                    var isNotZero = bits != 0 ? 1 : 0;
                    bytes[count] = (byte)((type * isNotZero) | (int)nullMask);
                    BinaryPrimitives.WriteUInt64LittleEndian(bytes[(count + 1)..], bits);
                    count += 1 + isNotZero * Unsafe.SizeOf<T>();
                }

                writer.GiveBack(bytes.Length - count);
            }
        }

        /// <summary>
        /// Returns the text of the number that was written, which depends on whether it was written as a float or as a double.
        /// </summary>
        internal static string? ReadAsString(BonReader reader)
        {
            return reader.ReadByte() switch
            {
                ZERO => "0",
                FLOAT => reader.ReadSingle().ToString(CultureInfo.InvariantCulture),
                DOUBLE => reader.ReadDouble().ToString(CultureInfo.InvariantCulture),
                _ => null
            };
        }
    }
}
