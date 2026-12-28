using System.Globalization;

namespace Bon.Serializer.Deserialization;

/// <summary>
/// Creates deserializers that read a native value (a number, a string or a char) as another native type.
/// The conversion rules can be found at <see cref="INativeSource"/>.
/// </summary>
internal static class NativeDeserializer
{
    /// <summary>
    /// Returns a method that reads binary data formatted according to the source schema and outputs a value of the target type.
    /// Returns null if the source schema or the target type is not supported by this class.
    /// </summary>
    public static Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType)
    {
        // Bookmark 659516266 (native serialization)
        // Every native schema type should be listed here.
        return sourceSchema.SchemaType switch
        {
            SchemaType.String => TryCreate<StringSource>(targetType),
            SchemaType.Byte => TryCreate<NumberSource<ByteReader, byte>>(targetType),
            SchemaType.SByte => TryCreate<NumberSource<SByteReader, sbyte>>(targetType),
            SchemaType.Short => TryCreate<NumberSource<ShortReader, short>>(targetType),
            SchemaType.UShort => TryCreate<NumberSource<UShortReader, ushort>>(targetType),
            SchemaType.Int => TryCreate<NumberSource<IntReader, int>>(targetType),
            SchemaType.UInt => TryCreate<NumberSource<UIntReader, uint>>(targetType),
            SchemaType.Long => TryCreate<NumberSource<LongReader, long>>(targetType),
            SchemaType.ULong => TryCreate<NumberSource<ULongReader, ulong>>(targetType),
            SchemaType.Float => TryCreate<NumberSource<FloatReader, float>>(targetType),
            SchemaType.Double => TryCreate<NumberSource<DoubleReader, double>>(targetType),
            SchemaType.NullableDecimal => TryCreate<NumberSource<DecimalReader, decimal>>(targetType),
            SchemaType.WholeNumber => TryCreate<NumberSource<WholeNumberReader, ulong>>(targetType),
            SchemaType.SignedWholeNumber => TryCreate<NumberSource<SignedWholeNumberReader, long>>(targetType),
            SchemaType.FractionalNumber => TryCreate<FractionalNumberSource>(targetType),
            SchemaType.Char => TryCreate<CharSource>(targetType),
            // The body is the same as that of a WholeNumber. The number is the day number. As a string it is written as a date.
            SchemaType.Date => targetType == typeof(string)
                ? (Read<string?>)(static input => NativeSerializer.ReadNullableDateOnly(input.Reader)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                : TryCreate<NumberSource<WholeNumberReader, ulong>>(targetType),
            // A Guid can also be read as a collection of bytes, but not by this class.
            SchemaType.Guid => targetType == typeof(string)
                ? (Read<string?>)(static input => NativeSerializer.ReadNullableGuid(input.Reader)?.ToString())
                : null,
            _ => null,
        };
    }

    private static Delegate? TryCreate<TSource>(Type targetType) where TSource : INativeSource
    {
        var type = targetType.UnwrapNullable(out var isNullable);

        // Bookmark 212882721
        return type switch
        {
            _ when type == typeof(string) => (Read<string?>)(static input => TSource.ReadString(input.Reader)),
            _ when type == typeof(bool) => isNullable
                ? (Read<bool?>)(static input => TSource.ReadBool(input.Reader))
                : (Read<bool>)(static input => TSource.ReadBool(input.Reader) ?? false),
            _ when type == typeof(char) => isNullable
                ? (Read<char?>)(static input => TSource.ReadChar(input.Reader))
                : (Read<char>)(static input => TSource.ReadChar(input.Reader) ?? default),
            _ when type == typeof(byte) => CreateForNumber<byte>(),
            _ when type == typeof(sbyte) => CreateForNumber<sbyte>(),
            _ when type == typeof(short) => CreateForNumber<short>(),
            _ when type == typeof(ushort) => CreateForNumber<ushort>(),
            _ when type == typeof(int) => CreateForNumber<int>(),
            _ when type == typeof(uint) => CreateForNumber<uint>(),
            _ when type == typeof(long) => CreateForNumber<long>(),
            _ when type == typeof(ulong) => CreateForNumber<ulong>(),
            _ when type == typeof(float) => CreateForNumber<float>(),
            _ when type == typeof(double) => CreateForNumber<double>(),
            _ when type == typeof(decimal) => CreateForNumber<decimal>(),
            _ => null,
        };

        Delegate CreateForNumber<T>() where T : struct, INumber<T> => isNullable
            ? (Read<T?>)(static input => TSource.ReadNumber<T>(input.Reader))
            : (Read<T>)(static input => TSource.ReadNumber<T>(input.Reader) ?? default);
    }
}
