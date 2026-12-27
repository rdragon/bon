namespace Bon.Serializer.Deserialization;

/// <summary>
/// This deserializer can transform some output types to other output types.
/// For example, if an output of type DateTime is expected, this deserializer first obtains a deserializer
/// for the output type long and then transforms the output of that deserializer to a DateTime.
/// </summary>
internal sealed class ConvertingDeserializer
{
    private readonly DeserializerStore _deserializerStore;

    /// <summary>
    /// Contains a factory for each output type.
    /// The factory returns a method of type <see cref="Read{T}"/>.
    /// The method reads binary data formatted according to the provided schema and outputs a value of the target type.
    /// </summary>
    private readonly Dictionary<Type, Func<Schema, Delegate>> _factories = [];

    public ConvertingDeserializer(DeserializerStore deserializerStore)
    {
        _deserializerStore = deserializerStore;
        AddNativeFactories();
    }

    private void AddNativeFactories()
    {
        // Bookmark 659516266 (native serialization)
        // All native types that are not supported by NativeDeserializer (bookmark 212882721) should be added here.
        // They should be mapped to types that are supported.
        // A value should be converted to the same number (or bytes) as when it is written, see the mapping at bookmark 988874999.
        // The types do not have to be the same. For example, a char is written as a WholeNumber, but read here via a ushort.
        AddFactory<char, ushort>(x => (char)x);
        AddFactory<DateTime, long>(x => x.ToDateTime());
        AddFactory<DateTimeOffset, long>(x => x.ToDateTimeOffset());
        AddFactory<TimeSpan, long>(x => x.ToTimeSpan());
        AddFactory<DateOnly, int>(x => x.ToDateOnly());
        AddFactory<TimeOnly, long>(x => x.ToTimeOnly());
        AddFactory<Guid, byte[]?>(x => x?.ToGuid() ?? default);

        AddFactory<char?, ushort?>(x => (char?)x);
        AddFactory<DateTime?, long?>(x => x?.TryToDateTime());
        AddFactory<DateTimeOffset?, long?>(x => x?.TryToDateTimeOffset());
        AddFactory<TimeSpan?, long?>(x => x?.ToTimeSpan());
        AddFactory<DateOnly?, int?>(x => x?.TryToDateOnly());
        AddFactory<TimeOnly?, long?>(x => x?.TryToTimeOnly());
        AddFactory<Guid?, byte[]?>(x => x?.ToGuid());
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
