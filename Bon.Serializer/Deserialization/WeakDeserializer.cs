namespace Bon.Serializer.Deserialization;

/// <summary>
/// This deserializer can transform some output types to other output types.
/// For example, if an output of type bool is expected, this deserializer first obtains a deserializer
/// for the output type ulong? and then transforms the output of that deserializer to a bool.
/// </summary>
internal sealed class WeakDeserializer
{
    private readonly DeserializerStore _deserializerStore;

    /// <summary>
    /// Contains a factory for each output type.
    /// The factory returns a method of type <see cref="Read{T}"/>.
    /// The method reads binary data formatted according to the provided schema and outputs a value of the target type.
    /// </summary>
    private readonly Dictionary<Type, Func<Schema, Delegate>> _factories = [];

    public WeakDeserializer(DeserializerStore deserializerStore)
    {
        _deserializerStore = deserializerStore;
        AddNativeFactories();
    }

    private void AddNativeFactories()
    {
        // Bookmark 659516266 (native serialization)
        // All native types that cannot be found in the NativeType enum (bookmark 212882721) should be added here.
        // They should be mapped to types that can be found in the enum.
        // This mapping should be in sync with the mapping at bookmark 988874999.
        AddBoolFactory<bool>(x => x ?? false);
        AddFactory<decimal, decimal?>(x => x ?? 0);
        AddFactory<char, ulong?>(x => (char)(x ?? 0));
        AddFactory<DateTime, long>(x => x.ToDateTime());
        AddFactory<DateTimeOffset, long>(x => x.ToDateTimeOffset());
        AddFactory<TimeSpan, long>(x => x.ToTimeSpan());
        AddFactory<DateOnly, int>(x => x.ToDateOnly());
        AddFactory<TimeOnly, long>(x => x.ToTimeOnly());
        AddFactory<Guid, byte[]?>(x => x?.ToGuid() ?? default);

        AddBoolFactory<bool?>(x => x);
        AddFactory<byte?, ulong?>(x => (byte?)x);
        AddFactory<sbyte?, long?>(x => (sbyte?)x);
        AddFactory<short?, long?>(x => (short?)x);
        AddFactory<ushort?, ulong?>(x => (ushort?)x);
        AddFactory<int?, long?>(x => (int?)x);
        AddFactory<uint?, ulong?>(x => (uint?)x);
        AddFactory<float?, double?>(x => (float?)x);
        AddFactory<char?, ulong?>(x => (char?)x);
        AddFactory<DateTime?, long?>(x => x?.TryToDateTime());
        AddFactory<DateTimeOffset?, long?>(x => x?.TryToDateTimeOffset());
        AddFactory<TimeSpan?, long?>(x => x?.ToTimeSpan());
        AddFactory<DateOnly?, int?>(x => x?.TryToDateOnly());
        AddFactory<TimeOnly?, long?>(x => x?.TryToTimeOnly());
        AddFactory<Guid?, byte[]?>(x => x?.ToGuid());
    }

    /// <summary>
    /// Every number other than zero is true, after truncating it to an integer.
    /// The number is read as a ulong? and not as a byte, because that would turn 256 into false.
    /// A decimal is not read as a ulong? either, because that would turn negative numbers into false.
    /// </summary>
    private void AddBoolFactory<T>(Func<bool?, T> func)
    {
        _factories[typeof(T)] = schema =>
        {
            if (schema.SchemaType == SchemaType.NullableDecimal)
            {
                var readDecimal = _deserializerStore.GetDeserializer<decimal?>(schema);
                return (Read<T>)(input => func(readDecimal(input) is { } x ? decimal.Truncate(x) != 0 : null));
            }

            var read = _deserializerStore.GetDeserializer<ulong?>(schema);
            return (Read<T>)(input => func(read(input) is { } x ? x != 0 : null));
        };
    }

    /// <summary>
    /// Also called by the source generation context, which adds factories for enum types.
    /// </summary>
    public void AddFactory<T1, T2>(Func<T2, T1> func)
    {
        _factories[typeof(T1)] = schema =>
        {
            var read = _deserializerStore.GetDeserializer<T2>(schema);
            return (Read<T1>)(input => func(read(input)));
        };
    }

    public Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType) =>
        _factories.TryGetValue(targetType, out var factory) ? factory(sourceSchema) : null;
}
