using System.Runtime.CompilerServices;

namespace Bon.Serializer.Deserialization;

/// <summary>
/// This deserializer can transform some output types to other output types.
/// For example, if an output of type DateTime is expected, this deserializer first obtains a deserializer
/// for the output type long and then transforms the output of that deserializer to a DateTime.
/// </summary>
internal sealed class ConvertingDeserializer(DeserializerStore deserializerStore) : IUseReflection
{
    /// <summary>
    /// Returns a method of type <see cref="Read{T}"/> that reads binary data formatted according to the source schema and outputs a value
    /// of the target type. Returns null if the target type is not supported by this class, or if the data cannot be converted.
    /// </summary>
    public Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType)
    {
        var type = targetType.UnwrapNullable(out var isNullable);

        if (type.IsEnum)
        {
            return this.CallPrivateMethod(
                nameof(CreateEnumDeserializer), [type, Enum.GetUnderlyingType(type)], sourceSchema, isNullable);
        }

        // Bookmark 659516266 (native serialization)
        // All native types that are not supported by NativeDeserializer (bookmark 212882721) should be added here.
        // They should be mapped to types that are supported.
        // A value should be converted to the same number (or bytes) as when it is written, see the mapping at bookmark 988874999.
        // The types do not have to be the same. For example, a DateOnly is written as a Date, but read here via a long.
        return sourceSchema.SchemaType switch
        {
            // A string with a number is converted like that number. Any other string is parsed as a date or time.
            SchemaType.String => type switch
            {
                _ when type == typeof(DateTime) => FromTimeString(x => x.TryToDateTime(), x => x.TryParseDateTime(), 0L.ToDateTime()),
                _ when type == typeof(DateTimeOffset) => FromTimeString(x => x.TryToDateTimeOffset(), x => x.TryParseDateTimeOffset()),
                _ when type == typeof(TimeSpan) => FromTimeString(x => x.ToTimeSpan(), x => x.TryParseTimeSpan()),
                _ when type == typeof(DateOnly) => FromTimeString(x => x.TryToDateOnly(), x => x.TryParseDateOnly()),
                _ when type == typeof(TimeOnly) => FromTimeString(x => x.TryToTimeOnly(), x => x.TryParseTimeOnly()),
                _ when type == typeof(Guid) => FromString(x => x.TryParseGuid(), isNullable),
                _ => null,
            },

            // A DateTime is read from a number of ticks, but a Date contains a number of days.
            SchemaType.Date when type == typeof(DateTime) => isNullable
                ? Convert<DateOnly?, DateTime?>(sourceSchema, x => x?.ToDateTime())
                : Convert<DateOnly, DateTime>(sourceSchema, x => x.ToDateTime()),
            SchemaType.Date when type == typeof(DateTimeOffset) => isNullable
                ? Convert<DateOnly?, DateTimeOffset?>(sourceSchema, x => x?.ToDateTimeOffset())
                : Convert<DateOnly, DateTimeOffset>(sourceSchema, x => x.ToDateTimeOffset()),

            _ => type switch
            {
                _ when type == typeof(DateTime) => FromNumber(x => x.ToDateTime(), x => x.TryToDateTime()),
                _ when type == typeof(DateTimeOffset) => FromNumber(x => x.ToDateTimeOffset(), x => x.TryToDateTimeOffset()),
                _ when type == typeof(TimeSpan) => FromNumber(x => x.ToTimeSpan(), x => x.ToTimeSpan()),
                _ when type == typeof(DateOnly) => FromNumber(x => x.ToDateOnly(), x => x.TryToDateOnly()),
                _ when type == typeof(TimeOnly) => FromNumber(x => x.ToTimeOnly(), x => x.TryToTimeOnly()),
                _ when type == typeof(Guid) => TryCreateGuidDeserializer(sourceSchema, isNullable),
                _ => null,
            },
        };

        Delegate FromNumber<T>(Func<long, T> convert, Func<long, T?> tryConvert) where T : struct => isNullable
            ? Convert<long?, T?>(sourceSchema, x => x is { } number ? tryConvert(number) : null)
            : Convert(sourceSchema, convert);

        // No text is both a number and a date or time, so the date or time is tried first, which is much faster for a date or time.
        Delegate FromTimeString<T>(Func<long, T?> fromNumber, Func<string?, T?> parse, T defaultValue = default) where T : struct =>
            FromString(
                text => parse(text) ?? (StringSource.ParseNumber<long>(text) is { } number ? fromNumber(number) : null),
                isNullable,
                defaultValue);
    }

    private Read<TTo> Convert<TFrom, TTo>(Schema sourceSchema, Func<TFrom, TTo> convert)
    {
        var read = deserializerStore.GetDeserializer<TFrom>(sourceSchema);

        return input => convert(read(input));
    }

    private static Delegate FromString<T>(Func<string?, T?> parse, bool isNullable, T defaultValue = default) where T : struct => isNullable
        ? (Read<T?>)(input => parse(NativeSerializer.ReadString(input.Reader)))
        : (Read<T>)(input => parse(NativeSerializer.ReadString(input.Reader)) ?? defaultValue);

    /// <summary>
    /// A Guid can only be read from a Guid, a string or an array of bytes.
    /// </summary>
    private static Delegate? TryCreateGuidDeserializer(Schema sourceSchema, bool isNullable) =>
        sourceSchema.SchemaType != SchemaType.Guid && !sourceSchema.Equals(Schema.ByteArray) ? null :
        isNullable ? (Read<Guid?>)(static input => NativeSerializer.ReadNullableGuid(input.Reader)) :
        (Read<Guid>)(static input => NativeSerializer.ReadGuid(input.Reader));

    /// <summary>
    /// An enum is read from its underlying type, or from a string with a name or a number.
    /// </summary>
    private Delegate CreateEnumDeserializer<TEnum, TNumber>(Schema sourceSchema, bool isNullable)
        where TEnum : struct, Enum
        where TNumber : struct, INumber<TNumber>
    {
        if (sourceSchema.SchemaType != SchemaType.String)
        {
            return isNullable
                ? Convert<TNumber?, TEnum?>(sourceSchema, x => x is { } number ? FromNumber(number) : null)
                : Convert<TNumber, TEnum>(sourceSchema, FromNumber);
        }

        // TryParse combines the values of comma-separated names, also if the enum is not a flags enum.
        // "Monday, Tuesday" would then become Wednesday.
        var allowComma = typeof(TEnum).IsDefined(typeof(FlagsAttribute), inherit: false);

        // Names that only differ in casing are allowed in an enum, so an exact match is tried first.
        // The last step is for numbers that TryParse does not accept, such as "3.7" and numbers that do not fit.
        return FromString<TEnum>(
            text =>
                !allowComma && text?.Contains(',') == true ? null :
                Enum.TryParse(text, out TEnum value) || Enum.TryParse(text, ignoreCase: true, out value) ? value :
                StringSource.ParseNumber<TNumber>(text) is { } number ? FromNumber(number) :
                null,
            isNullable);

        static TEnum FromNumber(TNumber number) => Unsafe.BitCast<TNumber, TEnum>(number);
    }
}
