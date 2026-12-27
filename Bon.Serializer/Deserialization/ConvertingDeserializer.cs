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
    /// The factory returns null if data with the provided schema cannot be converted.
    /// </summary>
    private readonly Dictionary<Type, Func<Schema, Delegate?>> _factories = [];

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
        // The types do not have to be the same. For example, a DateOnly is written as a Date, but read here via a long.
        AddDateTimeFactory<DateTime, long, DateOnly>(x => x.ToDateTime(), x => x.ToDateTime());
        AddDateTimeFactory<DateTimeOffset, long, DateOnly>(x => x.ToDateTimeOffset(), x => x.ToDateTimeOffset());
        AddFactory<TimeSpan, long>(x => x.ToTimeSpan());
        AddFactory<DateOnly, long>(x => x.ToDateOnly());
        AddFactory<TimeOnly, long>(x => x.ToTimeOnly());
        AddGuidFactory(x => x ?? default);

        AddDateTimeFactory<DateTime?, long?, DateOnly?>(x => x?.TryToDateTime(), x => x?.ToDateTime());
        AddDateTimeFactory<DateTimeOffset?, long?, DateOnly?>(x => x?.TryToDateTimeOffset(), x => x?.ToDateTimeOffset());
        AddFactory<TimeSpan?, long?>(x => x?.ToTimeSpan());
        AddFactory<DateOnly?, long?>(x => x?.TryToDateOnly());
        AddFactory<TimeOnly?, long?>(x => x?.TryToTimeOnly());
        AddGuidFactory(x => x);
    }

    /// <summary>
    /// A DateTime is read from a number of ticks, but data with schema type Date contains a number of days.
    /// </summary>
    private void AddDateTimeFactory<T, TTicks, TDate>(Func<TTicks, T> fromTicks, Func<TDate, T> fromDate)
    {
        var ticksFactory = CreateFactory(fromTicks);
        var dateFactory = CreateFactory(fromDate);
        _factories[typeof(T)] = schema => schema.SchemaType == SchemaType.Date ? dateFactory(schema) : ticksFactory(schema);
    }

    /// <summary>
    /// A Guid can only be read from a Guid, a string or an array of bytes.
    /// </summary>
    private void AddGuidFactory<T>(Func<Guid?, T> func)
    {
        _factories[typeof(T)] = schema =>
            schema.SchemaType == SchemaType.String ? (Read<T>)(input => func(NativeReader.ReadString(input.Reader).TryParseGuid())) :
            schema.SchemaType == SchemaType.Guid || schema.Equals(Schema.ByteArray) ? (Read<T>)(input => func(NativeReader.ReadGuid(input.Reader))) :
            null;
    }

    /// <summary>
    /// Also called by the source generation context, which adds factories for enum types.
    /// </summary>
    public void AddFactory<T1, T2>(Func<T2, T1> func) => _factories[typeof(T1)] = CreateFactory(func);

    private Func<Schema, Delegate?> CreateFactory<T1, T2>(Func<T2, T1> func)
    {
        return schema =>
        {
            var read = _deserializerStore.GetDeserializer<T2>(schema);
            return (Read<T1>)(input => func(read(input)));
        };
    }

    public Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType) =>
        _factories.TryGetValue(targetType, out var factory) ? factory(sourceSchema) : null;
}
