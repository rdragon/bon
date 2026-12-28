using System.Globalization;
using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization
{
    public static class FractionalNumberSerializer
    {
        private const byte ZERO = 0;
        private const byte FLOAT = 253;
        private const byte DOUBLE = 252;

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
