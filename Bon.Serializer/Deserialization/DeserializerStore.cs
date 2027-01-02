using System.Diagnostics.CodeAnalysis;

namespace Bon.Serializer.Deserialization;

internal sealed partial class DeserializerStore : IUseReflection
{
    private readonly SchemaStore _schemaStore;
    private readonly SkipperStore _skipperStore;
    private readonly RecordDeserializer _recordDeserializer;
    private readonly UnionDeserializer _unionDeserializer;
    private readonly CollectionDeserializer _collectionDeserializer;
    private readonly DictionaryDeserializer _dictionaryDeserializer;
    private readonly TupleDeserializer _tupleDeserializer;
    private readonly ConvertingDeserializer _convertingDeserializer;

    /// <summary>
    /// Contains all deserializer methods.
    /// The methods are of type <see cref="Read{T}"/>.
    /// These methods read binary data with schema SourceSchema and return a value of type TargetType.
    /// Initially populated by <see cref="AddNativeReaders"/> and the source generation context.
    /// New methods will be added on-the-fly.
    /// </summary>
    private readonly ConcurrentDictionary<(Schema SourceSchema, Type TargetType), Delegate> _deserializers = new();

    /// <summary>
    /// Contains the methods of type <see cref="ReadElements{T}"/> for the structs of the source generation context.
    /// This dictionary becomes read-only after the source generation context has run.
    /// </summary>
    private readonly Dictionary<(Schema SourceSchema, Type TargetType), Delegate> _elementsReaders = [];

    /// <summary>
    /// Created on first use, because it takes time and most programs only read messages that have the schemas of the current types.
    /// </summary>
    private readonly Lazy<ConversionFacade> _conversions;

    public DeserializerStore(SchemaStore schemaStore, ISourceGenerationContext sourceGenerationContext)
    {
        _schemaStore = schemaStore;
        _conversions = new(() =>
        {
            var conversions = new ConversionFacade();
            sourceGenerationContext.AddConversions(conversions);

            return conversions;
        });
        _skipperStore = new();
        _recordDeserializer = new(this, _skipperStore);
        _unionDeserializer = new(this);
        _collectionDeserializer = new(this);
        _dictionaryDeserializer = new(this);
        _tupleDeserializer = new(this);
        _convertingDeserializer = new(this);
    }

    public ConversionFacade Conversions => _conversions.Value;

    /// <summary>
    /// Returns a method that reads binary data formatted according to the source schema and outputs a value of the target type.
    /// </summary>
    public Read<T> GetDeserializer<T>(Schema sourceSchema) =>
        (Read<T>)_deserializers.GetOrAdd(
            (sourceSchema, typeof(T)),
            static (key, store) => store.CreateDeserializer<T>(key.SourceSchema),
            this);

    /// <summary>
    /// Returns a method that reads multiple values at once.
    /// Returns null if there is no such method, then <see cref="GetDeserializer{T}"/> should be used.
    /// </summary>
    public ReadElements<T>? TryGetElementsReader<T>(Schema sourceSchema)
    {
        if (typeof(T).IsNumberOrEnum() && sourceSchema.Equals(_schemaStore.GetOrAddSchema(typeof(T))))
        {
            return (ReadElements<T>)this.CallPrivateMethod(nameof(CreateNumbersReader), [typeof(T)]);
        }

        if (Nullable.GetUnderlyingType(typeof(T)) is { IsEnum: false } type && type.IsNumberOrEnum())
        {
            return (ReadElements<T>?)this.CallPrivateMethod(nameof(TryCreateNullableNumbersReader), [type], sourceSchema);
        }

        return (ReadElements<T>?)_elementsReaders.GetValueOrDefault((sourceSchema, typeof(T)));
    }

    /// <summary>
    /// Numbers have the same bytes in the message as in memory, so a collection of them can be read all at once.
    /// </summary>
    private static ReadElements<T> CreateNumbersReader<T>() where T : unmanaged =>
        static (input, elements) => input.Reader.ReadNumbers(elements);

    /// <summary>
    /// Returns null if the source schema is not one of the schemas that nullable numbers have.
    /// </summary>
    private static ReadElements<T?>? TryCreateNullableNumbersReader<T>(Schema sourceSchema) where T : struct, INumber<T> => sourceSchema.SchemaType switch
    {
        SchemaType.WholeNumber => static (input, elements) => WholeNumberSerializer.ReadNullableNumbers(input.Reader, elements, isSigned: false),
        SchemaType.SignedWholeNumber => static (input, elements) => WholeNumberSerializer.ReadNullableNumbers(input.Reader, elements, isSigned: true),
        SchemaType.FractionalNumber => ReadNullableFractionalNumbers,
        _ => null,
    };

    /// <summary>
    /// This is about three times as fast as calling a <see cref="Read{T}"/> method for each number. Returning a nullable number from such a
    /// method is slow, because the processor has to wait until both parts of it (the number and whether there is one) have been stored.
    /// </summary>
    /// <remarks>
    /// Reading without branches, like <see cref="WholeNumberSerializer.ReadNullableNumbers"/> does, is not used here. It is about 20% faster
    /// if a quarter of the numbers is null in an unpredictable order, and more if there are also many zeros. But without nulls it takes more
    /// than twice as long, because the processor then cannot start with the next number before it knows the size of the current one.
    /// </remarks>
    [SuppressMessage("Performance", "CA1517", Justification = "The elements are written to, so the span cannot be read-only.")]
    private static void ReadNullableFractionalNumbers<T>(BonInput input, Span<T?> elements) where T : struct, INumber<T>
    {
        foreach (ref var element in elements)
        {
            element = FractionalNumberSource.ReadNumber<T>(input.Reader);
        }
    }

    /// <summary>
    /// Returns a method that reads binary data formatted according to the source schema and outputs a value of the target type.
    /// </summary>
    public Delegate GetDeserializer(Schema sourceSchema, Type targetType) =>
        _deserializers.GetOrAdd(
            (sourceSchema, targetType),
            static (key, store) => store.CallPrivateMethod(nameof(CreateDeserializer), [key.TargetType], key.SourceSchema),
            this);

    /// <summary>
    /// Returns a method that reads binary data formatted according to the source schema and outputs a value of the target type.
    /// </summary>
    private Delegate CreateDeserializer<T>(Schema sourceSchema)
    {
        var targetType = typeof(T);

        // The target schema is required for the record and union deserialization.
        // This call also makes sure that the target type is deserializable.
        var targetSchema = _schemaStore.GetOrAddSchema(targetType);

        return
            KeyValuePairHelper.TryCreateDeserializer(this, sourceSchema, targetType) ??
            _convertingDeserializer.TryCreateDeserializer(sourceSchema, targetType) ??
            NativeDeserializer.TryCreateDeserializer(sourceSchema, targetType) ??
            TryCreateGuidToCollectionDeserializer<T>(sourceSchema, targetSchema) ??
            _collectionDeserializer.TryCreateDeserializer<T>(sourceSchema) ??
            _dictionaryDeserializer.TryCreateDeserializer(sourceSchema, targetType) ??
            _tupleDeserializer.TryCreateDeserializer(sourceSchema, targetType) ??
            _recordDeserializer.TryCreateDeserializer<T>(sourceSchema, targetSchema) ??
            _unionDeserializer.TryCreateDeserializer<T>(sourceSchema, targetSchema) ??
            GetSkipper<T>(sourceSchema);
    }

    /// <summary>
    /// The body of a Guid is the same as that of an array of bytes, so it can be read as any collection that can be read from such an array.
    /// </summary>
    private Read<T>? TryCreateGuidToCollectionDeserializer<T>(Schema sourceSchema, Schema targetSchema) =>
        sourceSchema.SchemaType == SchemaType.Guid && targetSchema.IsArray ? GetDeserializer<T>(Schema.ByteArray) : null;

    /// <summary>
    /// Returns a method that reads binary data formatted according to the schema and returns the default value for the target type.
    /// </summary>
    public Read<T?> GetSkipper<T>(Schema schema)
    {
        var skipper = _skipperStore.GetSkipper(schema);

        return input =>
        {
            skipper(input);

            return default;
        };
    }

    public int DeserializerCount => _deserializers.Count;
}
