using System.Text.Json.Nodes;

namespace Bon.Serializer;

internal static class ExtensionMethods
{
    public static Type? TryGetElementTypeOfArray(this Type type)
    {
        if (type.IsArray)
        {
            return type.GetElementType();
        }

        if (!type.IsGenericType || !type.IsAssignableTo(typeof(IEnumerable)))
        {
            return null;
        }

        var typeArguments = type.GetGenericArguments();

        if (typeArguments.Length != 1)
        {
            return null;
        }

        return typeArguments[0];
    }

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

    public static (Type KeyType, Type ValueType)? TryGetTypeArgumentsOfDictionary(this Type type)
    {
        if (!type.IsGenericType)
        {
            return null;
        }

        var typeArguments = type.GetGenericArguments();

        if (typeArguments.Length != 2)
        {
            return null;
        }

        var genericTypeDefinition = type.GetGenericTypeDefinition();

        if (!type.IsAssignableTo(typeof(IDictionary)) &&
            genericTypeDefinition != typeof(IReadOnlyDictionary<,>) &&
            genericTypeDefinition != typeof(IDictionary<,>))
        {
            return null;
        }

        return (typeArguments[0], typeArguments[1]);
    }

    public static Tuple2Type? TryGetTuple2Type(this Type type)
    {
        type = type.UnwrapNullable(out var isNullable);

        if (!type.IsGenericType)
        {
            return null;
        }

        if (type.TryGetGenericTypeDefinition() != typeof(ValueTuple<,>))
        {
            return null;
        }

        var typeArguments = type.GetGenericArguments();

        return new(typeArguments[0], typeArguments[1], isNullable);
    }

    public static Tuple3Type? TryGetTuple3Type(this Type type)
    {
        type = type.UnwrapNullable(out var isNullable);

        if (!type.IsGenericType)
        {
            return null;
        }

        if (type.TryGetGenericTypeDefinition() != typeof(ValueTuple<,,>))
        {
            return null;
        }

        var typeArguments = type.GetGenericArguments();

        return new(typeArguments[0], typeArguments[1], typeArguments[2], isNullable);
    }

    public static MethodInfo GetPrivateMethod(this IUseReflection instance, string methodName)
    {
        return
            instance.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance) ??
            throw new ArgumentException($"Method not found.", methodName);
    }

    public static MethodInfo GetPrivateStaticMethod(this Type type, string methodName)
    {
        return
            type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static) ??
            throw new ArgumentException($"Method not found.", methodName);
    }

    public static T CallPrivateStaticMethod<T>(this Type type, string methodName, Type[] typeArguments)
    {
        return (T)type
            .GetPrivateStaticMethod(methodName)
            .MakeGenericMethod(typeArguments)
            .Invoke(null, null)!;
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
    public static int ToInt(this DateOnly value) => value.DayNumber;
    public static long ToLong(this TimeOnly value) => value.Ticks;
    public static byte[] ToByteArray(this Guid guid) => guid.ToByteArray();

    public static DateTime ToDateTime(this long value) => new(value, DateTimeKind.Utc);
    public static DateTimeOffset ToDateTimeOffset(this long value) => new(value, TimeSpan.Zero);
    public static TimeSpan ToTimeSpan(this long value) => new(value);
    public static DateOnly ToDateOnly(this int value) => DateOnly.FromDayNumber(value);
    public static DateOnly ToDateOnly(this long value) => DateOnly.FromDayNumber((int)value);
    public static TimeOnly ToTimeOnly(this long value) => new(value);
    public static Guid? ToGuid(this byte[]? value) => value?.Length == 16 ? new(value) : null;

    public static string ToHexString(this byte[] bytes) =>
        string.Join(" ", Convert.ToHexString(bytes).Chunk(2).Select(xs => new string(xs)));

    public static bool IsNullable(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsNullable) != 0;

    public static bool IsCustomSchema(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsCustom) != 0;

    public static bool IsNativeSchema(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsNative) != 0;

    public static bool IsTupleSchema(this SchemaType schemaType) => (schemaType.GetSchemaFlags() & SchemaFlags.IsTuple) != 0;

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
        SchemaType.NullableDecimal => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.WholeNumber => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.SignedWholeNumber => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.FractionalNumber => SchemaFlags.IsNative | SchemaFlags.IsNullable,
        SchemaType.Array => SchemaFlags.IsNullable,
        SchemaType.Tuple2 => SchemaFlags.IsTuple,
        SchemaType.NullableTuple2 => SchemaFlags.IsTuple | SchemaFlags.IsNullable,
        SchemaType.Tuple3 => SchemaFlags.IsTuple,
        SchemaType.NullableTuple3 => SchemaFlags.IsTuple | SchemaFlags.IsNullable,
    };
}
