using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Bon.Serializer;

internal static partial class ExtensionMethods
{
    /// <summary>
    /// Returns the element type if the type is one of the supported collection types, not including dictionaries.
    /// Other collection types, such as <see cref="Queue{T}"/>, result in null.
    /// </summary>
    public static Type? TryGetElementTypeOfArray(this Type type)
    {
        if (type.IsSZArray)
        {
            return type.GetElementType();
        }

        var genericTypeDefinition = type.TryGetGenericTypeDefinition();

        if (genericTypeDefinition == typeof(List<>) ||
            genericTypeDefinition == typeof(IList<>) ||
            genericTypeDefinition == typeof(IReadOnlyList<>) ||
            genericTypeDefinition == typeof(ICollection<>) ||
            genericTypeDefinition == typeof(IReadOnlyCollection<>) ||
            genericTypeDefinition == typeof(IEnumerable<>) ||
            type.IsSet())
        {
            return type.GetGenericArguments()[0];
        }

        return null;
    }

    /// <summary>
    /// Returns whether the type is one of the supported set types.
    /// </summary>
    public static bool IsSet(this Type type)
    {
        var genericTypeDefinition = type.TryGetGenericTypeDefinition();

        return
            genericTypeDefinition == typeof(HashSet<>) ||
            genericTypeDefinition == typeof(ISet<>) ||
            genericTypeDefinition == typeof(IReadOnlySet<>);
    }

    /// <summary>
    /// Returns whether a collection of this type can be written and read all at once, see <see cref="BonWriter.WriteNumbers"/>.
    /// These are the enums and all number types except decimal. The type code of an enum is that of its underlying type.
    /// </summary>
    public static bool IsNumberOrEnum(this Type type) => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Double;

    /// <summary>
    /// If the type is a nullable value type, its inner type is returned.
    /// Otherwise the type is returned as is.
    /// </summary>
    public static Type UnwrapNullable(this Type type, out bool wasNullable)
    {
        wasNullable = type.IsNullableValueType();
        return wasNullable ? type.GetGenericArguments()[0] : type;
    }

    public static bool IsNullableValueType(this Type type) =>
        type.TryGetGenericTypeDefinition() == typeof(Nullable<>);

    public static Type? TryGetGenericTypeDefinition(this Type type) =>
        type.IsGenericType ? type.GetGenericTypeDefinition() : null;

    private static readonly Dictionary<Type, string> _csharpKeywords = new()
    {
        [typeof(void)] = "void",
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(char)] = "char",
        [typeof(string)] = "string",
        [typeof(object)] = "object",
    };

    /// <summary>
    /// Returns the name of the type as it would be written in C# code, for example
    /// <c>System.Collections.Generic.List&lt;string&gt;</c>, <c>Namespace.Outer.Inner</c>, <c>int?</c> or <c>(int, string)[]</c>.
    /// </summary>
    public static string ToCSharpName(this Type type)
    {
        if (type.IsArray)
        {
            return type.GetElementType()!.ToCSharpName() + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        }

        if (type.IsGenericParameter)
        {
            return type.Name;
        }

        if (_csharpKeywords.TryGetValue(type, out var keyword))
        {
            return keyword;
        }

        if (type.IsNullableValueType())
        {
            return type.GetGenericArguments()[0].ToCSharpName() + "?";
        }

        if (type.IsValueTupleWithTwoToSevenItems())
        {
            return "(" + string.Join(", ", type.GetGenericArguments().Select(ToCSharpName)) + ")";
        }

        return GetNameOfClassOrStruct(type, type.IsGenericType ? type.GetGenericArguments() : []);
    }

    private static bool IsValueTupleWithTwoToSevenItems(this Type type) =>
        type.IsGenericType &&
        type.Namespace == "System" &&
        type.Name.StartsWith("ValueTuple`", StringComparison.Ordinal) &&
        type.GetGenericArguments().Length is >= 2 and <= 7;

    /// <param name="arguments">
    /// All generic arguments of the type, including those of the types it is nested in.
    /// </param>
    private static string GetNameOfClassOrStruct(Type type, Type[] arguments)
    {
        var declaringType = type.DeclaringType;
        var prefix = declaringType is { } ? GetNameOfClassOrStruct(declaringType, arguments) + "." : type.Namespace is { } ? type.Namespace + "." : "";
        var name = type.Name;
        var backtick = name.IndexOf('`');

        if (backtick >= 0)
        {
            name = name[..backtick];
        }

        var firstOwnArgument = declaringType is { IsGenericType: true } ? declaringType.GetGenericArguments().Length : 0;
        var ownArgumentCount = type.IsGenericType ? type.GetGenericArguments().Length - firstOwnArgument : 0;
        var suffix = ownArgumentCount > 0
            ? "<" + string.Join(", ", arguments.Skip(firstOwnArgument).Take(ownArgumentCount).Select(ToCSharpName)) + ">"
            : "";

        return prefix + name + suffix;
    }

    /// <summary>
    /// Returns the key and value type if the type is one of the supported dictionary types.
    /// </summary>
    public static (Type KeyType, Type ValueType)? TryGetTypeArgumentsOfDictionary(this Type type)
    {
        var genericTypeDefinition = type.TryGetGenericTypeDefinition();

        if (genericTypeDefinition == typeof(Dictionary<,>) ||
            genericTypeDefinition == typeof(IDictionary<,>) ||
            genericTypeDefinition == typeof(IReadOnlyDictionary<,>))
        {
            var typeArguments = type.GetGenericArguments();

            return (typeArguments[0], typeArguments[1]);
        }

        return null;
    }

    /// <summary>
    /// Returns the item types if the type is a value tuple with two or three items, or the nullable form of such a tuple.
    /// </summary>
    public static TupleType? TryGetTupleType(this Type type)
    {
        type = type.UnwrapNullable(out var isNullable);
        var genericTypeDefinition = type.TryGetGenericTypeDefinition();

        return genericTypeDefinition == typeof(ValueTuple<,>) || genericTypeDefinition == typeof(ValueTuple<,,>)
            ? new(type.GetGenericArguments(), isNullable)
            : null;
    }

    /// <summary>
    /// Calls a generic method that creates a delegate.
    /// </summary>
    public static Delegate CallPrivateMethod(
        this IUseReflection instance, string methodName, Type[] typeArguments, params object?[] arguments)
    {
        var method =
            instance.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static) ??
            throw new ArgumentException($"Method '{methodName}' not found.", nameof(methodName));

        return (Delegate)method.MakeGenericMethod(typeArguments).InvokeUnwrapped(instance, arguments)!;
    }

    /// <summary>
    /// Invokes the method without wrapping the exceptions it throws in a <see cref="TargetInvocationException"/>.
    /// </summary>
    public static object? InvokeUnwrapped(this MethodInfo method, object? instance, object?[]? arguments) =>
        method.Invoke(instance, BindingFlags.DoNotWrapExceptions, null, arguments, null);

    public static T CallPrivateStaticMethod<T>(this Type type, string methodName, Type[] typeArguments)
    {
        var method =
            type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static) ??
            throw new ArgumentException($"Method '{methodName}' not found.", nameof(methodName));

        return (T)method.MakeGenericMethod(typeArguments).InvokeUnwrapped(null, null)!;
    }

    public static JsonNode GetPropertyValue(this JsonObject jsonObject, string propertyName)
    {
        if (jsonObject.TryGetPropertyValue(propertyName, out var jsonNode) && jsonNode is { })
        {
            return jsonNode;
        }

        throw new ArgumentException($"Property '{propertyName}' not found or null.", nameof(propertyName));
    }

    // The reason for using extension methods is that you can then use the null-conditional operator "?.".

    public static ulong? ToNullableULong(this char value) => value;
    public static ulong? ToNullableULong(this DateOnly value) => (ulong)value.DayNumber;
    /// <summary>
    /// Returns the UTC ticks of the value.
    /// A <see cref="DateTimeKind.Local"/> value is converted to UTC.
    /// A <see cref="DateTimeKind.Unspecified"/> value is taken to already be UTC, so that the result does not depend on the
    /// time zone of the machine. (<see cref="DateTime.ToUniversalTime"/> would treat it as local time.)
    /// The kind is not stored, so deserializing always results in a <see cref="DateTimeKind.Utc"/> value.
    /// </summary>
    public static long ToLong(this DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime().Ticks : value.Ticks;
    public static long ToLong(this DateTimeOffset value) => value.UtcTicks;
    public static long ToLong(this TimeSpan value) => value.Ticks;
    public static long ToLong(this TimeOnly value) => value.Ticks;

    // Not every number is a valid date or time. Such a number can be found in a message if the member had another type when the
    // message was written. Reading a message does not fail because of a changed type, so these numbers result in the default value.

    public static DateTime? TryToDateTime(this long value) =>
        value >= 0 && value <= DateTime.MaxValue.Ticks ? new(value, DateTimeKind.Utc) : null;

    public static DateTimeOffset? TryToDateTimeOffset(this long value) =>
        value >= 0 && value <= DateTimeOffset.MaxValue.Ticks ? new(value, TimeSpan.Zero) : null;

    /// <summary>
    /// The value is a day number, or a number of ticks if it is too large to be a day number.
    /// This way a <see cref="DateTime"/> that is read as a <see cref="DateOnly"/> keeps its date. The schema cannot be used to tell the
    /// two apart, because a nullable DateTime has the same schema as a nullable number, and that number can be a day number.
    /// The largest day number is less than half a second when seen as ticks, so only times in the first half second of the year 1 are
    /// mistaken for a day number.
    /// </summary>
    public static DateOnly? TryToDateOnly(this long value) =>
        value >= 0 && value <= DateOnly.MaxValue.DayNumber ? DateOnly.FromDayNumber((int)value) :
        value.TryToDateTime() is { } dateTime ? DateOnly.FromDateTime(dateTime) : null;

    public static TimeOnly? TryToTimeOnly(this long value) =>
        value >= 0 && value <= TimeOnly.MaxValue.Ticks ? new(value) : null;

    public static DateTime ToDateTime(this long value) => value.TryToDateTime() ?? new(0, DateTimeKind.Utc);
    public static DateTimeOffset ToDateTimeOffset(this long value) => value.TryToDateTimeOffset() ?? default;
    public static TimeSpan ToTimeSpan(this long value) => new(value);

    /// <summary>
    /// Returns midnight UTC, because a DateTime is always deserialized as UTC.
    /// </summary>
    public static DateTime ToDateTime(this DateOnly value) => value.ToDateTime(default, DateTimeKind.Utc);
    public static DateTimeOffset ToDateTimeOffset(this DateOnly value) => new(value.ToDateTime());

    public static DateOnly ToDateOnly(this long value) => value.TryToDateOnly() ?? default;
    public static TimeOnly ToTimeOnly(this long value) => value.TryToTimeOnly() ?? default;
    public static Guid? TryParseGuid(this string? value) => Guid.TryParse(value, out var guid) ? guid : null;

    // Dates and times are only parsed from a few fixed formats, because the general parse methods of .NET guess the meaning of other text.
    // They would for example read "1,5" as January 5 of the current year, and the TimeSpan "30:15:00" as 30 days and 15 hours.

    // Hour 24, which is midnight at the end of the day in ISO 8601, is not supported.
    // .NET would move a date to the next day, and read a TimeOnly as midnight at the start of the day.
    private const string TimePattern = @"([01]\d|2[0-3]):\d{2}(:\d{2}(\.\d{1,7})?)?";

    /// <summary>
    /// Matches a date in ISO 8601 format, optionally followed by a time, optionally followed by an offset.
    /// </summary>
    [GeneratedRegex(
        @"^\s*\d{4}-\d{2}-\d{2}([T ]" + TimePattern + @"(Z|[+-]\d{2}:\d{2})?)?\s*$",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant)]
    private static partial Regex DateTimeRegex();

    [GeneratedRegex(
        @"^\s*-?(\d+\.)?" + TimePattern + @"\s*$",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant)]
    private static partial Regex TimeSpanRegex();

    [GeneratedRegex(
        @"^\s*" + TimePattern + @"\s*$",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant)]
    private static partial Regex TimeOnlyRegex();

    // The next three methods use the same parser, so that they accept the same text.

    /// <summary>
    /// The result is in UTC. This is the same as when a DateTime is written and read.
    /// Text without an offset is taken to be UTC.
    /// The format is checked with a regular expression, because that is much faster than TryParseExact with several formats.
    /// </summary>
    public static DateTimeOffset? TryParseDateTimeOffset(this string? value) =>
        value is null || !DateTimeRegex().IsMatch(value) ? null :
        TryParseInvariant(value, out var dateTime) ? dateTime.ToUniversalTime() :
        TryGetLimit(value.Trim());

    // DateTime.TryParse is not used, because it reads "0001-01-01T00:00:00+02:00", which is before the year 1 in UTC, as 22:00 on that day.
    private static bool TryParseInvariant(string value, out DateTimeOffset result) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
            out result);

    /// <summary>
    /// A valid date and time that is before the year 1 or after the year 9999 in UTC cannot be parsed. It results in the closest value.
    /// This only happens on the first and last day. The text is valid if it can be parsed after changing the year.
    /// </summary>
    private static DateTimeOffset? TryGetLimit(string value)
    {
        DateTimeOffset? limit =
            value.StartsWith("0001-01-01", StringComparison.Ordinal) ? DateTimeOffset.MinValue :
            value.StartsWith("9999-12-31", StringComparison.Ordinal) ? DateTimeOffset.MaxValue :
            null;

        return limit is not null && TryParseInvariant(string.Concat("2000", value.AsSpan(4)), out _) ? limit : null;
    }

    public static DateTime? TryParseDateTime(this string? value) => value.TryParseDateTimeOffset()?.UtcDateTime;

    /// <summary>
    /// The result is the date as written in the text. The time and the offset have no influence on it.
    /// </summary>
    public static DateOnly? TryParseDateOnly(this string? value)
    {
        if (value.TryParseDateTimeOffset() is null)
        {
            return null;
        }

        // The text is valid, so it starts with yyyy-MM-dd. This is much faster than DateOnly.ParseExact.
        var text = value.AsSpan().Trim();

        return new(ParseDigits(text[..4]), ParseDigits(text[5..7]), ParseDigits(text[8..10]));

        static int ParseDigits(ReadOnlySpan<char> digits) => int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The format is [-][d.]hh:mm[:ss[.fffffff]].
    /// Text with too many days to fit in a TimeSpan results in null, and not in the closest value like a number does.
    /// This is accepted, because it is rare (more than 10 million days) and would need a separate overflow check.
    /// </summary>
    public static TimeSpan? TryParseTimeSpan(this string? value) =>
        value is not null &&
        TimeSpanRegex().IsMatch(value) &&
        TimeSpan.TryParseExact(value.AsSpan().Trim(), "c", CultureInfo.InvariantCulture, out var timeSpan) ? timeSpan : null;

    /// <summary>
    /// The format is hh:mm[:ss[.fffffff]].
    /// The text is parsed as a TimeSpan, because that is much faster than TimeOnly.TryParseExact with several formats.
    /// </summary>
    public static TimeOnly? TryParseTimeOnly(this string? value) =>
        value is not null &&
        TimeOnlyRegex().IsMatch(value) &&
        TimeSpan.TryParseExact(value.AsSpan().Trim(), "c", CultureInfo.InvariantCulture, out var time) ? TimeOnly.FromTimeSpan(time) : null;

    public static string ToHexString(this byte[] bytes) =>
        string.Join(" ", Convert.ToHexString(bytes).Chunk(2).Select(xs => new string(xs)));

    public static bool IsNullable(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsNullable) != 0;

    public static int GetSchemaArgumentsCount(this SchemaType schemaType)
    {
        return schemaType switch
        {
            SchemaType.Array => 1,
            SchemaType.Tuple2 or SchemaType.NullableTuple2 => 2,
            SchemaType.Tuple3 or SchemaType.NullableTuple3 => 3,
            _ => 0,
        };
    }

    public static bool IsCustomSchema(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsCustom) != 0;

    public static bool IsNativeSchema(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsNative) != 0;

    public static SchemaFlags GetSchemaFlags(this SchemaType schemaType) => schemaType switch
    {
        SchemaType.Record => SchemaFlags.IsCustom,
        SchemaType.NullableRecord => SchemaFlags.IsCustom | SchemaFlags.IsNullable,
        SchemaType.Union => SchemaFlags.IsCustom | SchemaFlags.IsNullable,
        SchemaType.String => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.Byte => SchemaFlags.IsNative,
        SchemaType.SByte => SchemaFlags.IsNative,
        SchemaType.Short => SchemaFlags.IsNative,
        SchemaType.UShort => SchemaFlags.IsNative,
        SchemaType.Int => SchemaFlags.IsNative,
        SchemaType.UInt => SchemaFlags.IsNative,
        SchemaType.Long => SchemaFlags.IsNative,
        SchemaType.ULong => SchemaFlags.IsNative,
        SchemaType.Float => SchemaFlags.IsNative,
        SchemaType.Double => SchemaFlags.IsNative,
        // Both decimal and decimal? use this schema type. The schema is nullable because it can represent null.
        // The source generator (bookmark 662349317) deliberately does not mark it as nullable, see the comment there.
        // The same holds for Char and Date.
        SchemaType.NullableDecimal => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.WholeNumber => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.SignedWholeNumber => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.FractionalNumber => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.Char => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.Date => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.Guid => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.Array => SchemaFlags.IsNullable,
        SchemaType.Tuple2 => SchemaFlags.IsTuple,
        SchemaType.NullableTuple2 => SchemaFlags.IsTuple | SchemaFlags.IsNullable,
        SchemaType.Tuple3 => SchemaFlags.IsTuple,
        SchemaType.NullableTuple3 => SchemaFlags.IsTuple | SchemaFlags.IsNullable,
    };
}
