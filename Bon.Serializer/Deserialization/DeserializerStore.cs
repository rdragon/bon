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
    /// Contains the methods of type <see cref="ReadElements{T}"/>, for numbers (see <see cref="AddNativeReaders"/>) and for the structs
    /// and enums of the source generation context.
    /// This dictionary becomes read-only after the source generation context has run.
    /// </summary>
    private readonly Dictionary<(Schema SourceSchema, Type TargetType), Delegate> _elementsReaders = [];

    /// <summary>
    /// Contains for each member of each record and union the type of the member.
    /// For each <see cref="BonDerivedTypeAttribute"/> and <see cref="BonMemberAttribute"/> there is one entry in this dictionary.
    /// This dictionary becomes read-only after the source generation context has run.
    /// This dictionary gives easy access to the types of these members, which is helpful during deserialization.
    /// </summary>
    public Dictionary<(Type Type, int MemberId), Type> MemberTypes { get; } = [];

    public DeserializerStore(SchemaStore schemaStore)
    {
        _schemaStore = schemaStore;
        _skipperStore = new();
        _recordDeserializer = new(this, _skipperStore);
        _unionDeserializer = new(this);
        _collectionDeserializer = new(this);
        _dictionaryDeserializer = new(this);
        _tupleDeserializer = new(this);
        _convertingDeserializer = new(this);
    }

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
    public ReadElements<T>? TryGetElementsReader<T>(Schema sourceSchema) =>
        (ReadElements<T>?)_elementsReaders.GetValueOrDefault((sourceSchema, typeof(T)));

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

    public void AddEnum<TEnum, TNumber>(Func<TNumber, TEnum> fromNumber)
        where TEnum : unmanaged, Enum
        where TNumber : struct, INumber<TNumber>
    {
        _convertingDeserializer.AddEnum(fromNumber);
        _elementsReaders[(_schemaStore.GetOrAddSchema(typeof(TNumber)), typeof(TEnum))] = CreateNumbersReader<TEnum>();
    }
}
