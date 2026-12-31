using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Bon.Serializer.Test")]

namespace Bon.Serializer;

/// <summary>
/// Provides functionality to serialize objects to a binary format and to deserialize them back.
/// </summary>
public sealed partial class BonSerializer
{
    private readonly LayoutStore _layoutStore;
    private readonly WriterStore _writerStore;
    private readonly LayoutFileConnection _layoutFileConnection;
    private readonly DeserializerStore _deserializerStore;
    private readonly SchemaStore _schemaStore;

    private readonly MessageFormatStore _messageFormatStore;

    private readonly int _maxCollisions;

    /// <summary>
    /// See <see cref="SelfContainedSchema.GetSchemaWithUniqueLayoutIds"/>.
    /// </summary>
    private long _usedLayoutIdCount;

    /// <summary>
    /// Whether during the creation of the serializer new layouts were found and saved to the layout file.
    /// </summary>
    public bool FoundNewLayouts { get; }

    private BonSerializer(
        LayoutStore layoutStore,
        WriterStore writerStore,
        LayoutFileConnection layoutFileConnection,
        DeserializerStore deserializerStore,
        SchemaStore schemaStore,
        bool foundNewLayouts,
        bool selfContained,
        int? maxCollisions)
    {
        _layoutStore = layoutStore;
        _writerStore = writerStore;
        _layoutFileConnection = layoutFileConnection;
        _deserializerStore = deserializerStore;
        _schemaStore = schemaStore;
        _messageFormatStore = new(schemaStore, selfContained);
        _maxCollisions = maxCollisions ?? int.MaxValue;
        FoundNewLayouts = foundNewLayouts;
    }

    /// <summary>
    /// Creates a new <see cref="BonSerializer"/> instance that does not use a layout file.
    /// The messages that it writes are self-contained: they start with the layouts that are needed to read them.
    /// Every serializer can read these messages, but this serializer cannot read messages that need a layout file.
    /// </summary>
    /// <param name="bonSerializerContext">
    /// The context that contains information about the types that can be serialized and deserialized.
    /// </param>
    /// <param name="maxCollisions">
    /// The largest number of different elements of a set, or keys of a dictionary, that may end up in the same bucket of its hash table when
    /// a message is deserialized. If there are more then a <see cref="DeserializationFailedException"/> is thrown.
    /// Set this, for example to 100, if the messages come from an untrusted source. Otherwise a sender can choose elements that make reading
    /// a set or dictionary extremely slow.
    /// By default there is no limit, because valid elements with poor hash codes can also exceed it.
    /// </param>
    public static BonSerializer Create(IBonSerializerContext bonSerializerContext, int? maxCollisions = null)
    {
        // This does not block, because all methods of the in-memory layout file return a completed task.
        return CreateAsync(bonSerializerContext, new InMemoryLayoutFile(), writeGuidAsByteArray: false, selfContained: true, maxCollisions)
            .GetAwaiter().GetResult();
    }

    /// <summary>
    /// Creates a new <see cref="BonSerializer"/> instance.
    /// This method loads the layouts from the provided layout file and updates the layout file if any new layouts were found by
    /// the source generation context.
    /// </summary>
    /// <param name="bonSerializerContext">
    /// The context that contains information about the types that can be serialized and deserialized.
    /// </param>
    /// <param name="layoutFile">
    /// The layout file that is used to keep track of the known layouts.
    /// </param>
    /// <param name="writeGuidAsByteArray">
    /// If true then a <see cref="Guid"/> is written with the schema of a byte array instead of its own schema type.
    /// Set this to true as long as there are applications that use the same layout file or messages with a version of Bon that
    /// does not know the schema type <see cref="SchemaType.Guid"/>.
    /// Both formats can always be read, but a byte array cannot be read as a string.
    /// </param>
    /// <param name="maxCollisions">
    /// The largest number of different elements of a set, or keys of a dictionary, that may end up in the same bucket of its hash table when
    /// a message is deserialized. If there are more then a <see cref="DeserializationFailedException"/> is thrown.
    /// Set this, for example to 100, if the messages come from an untrusted source. Otherwise a sender can choose elements that make reading
    /// a set or dictionary extremely slow.
    /// By default there is no limit, because valid elements with poor hash codes can also exceed it.
    /// </param>
    public static Task<BonSerializer> CreateAsync(
        IBonSerializerContext bonSerializerContext,
        ILayoutFile layoutFile,
        bool writeGuidAsByteArray = false,
        int? maxCollisions = null) =>
        CreateAsync(bonSerializerContext, layoutFile, writeGuidAsByteArray, selfContained: false, maxCollisions);

    private static async Task<BonSerializer> CreateAsync(
        IBonSerializerContext bonSerializerContext,
        ILayoutFile layoutFile,
        bool writeGuidAsByteArray,
        bool selfContained,
        int? maxCollisions)
    {
        if (maxCollisions is int value)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(maxCollisions));
        }

        LayoutStore layoutStore = new();
        LayoutFileConnection layoutFileConnection = new(layoutFile, layoutStore);
        SchemaStore schemaStore = new();
        WriterStore writerStore = new();
        DeserializerStore deserializerStore = new(schemaStore, bonSerializerContext.SourceGenerationContext);
        BonFacade bonFacade = new(deserializerStore, writerStore);
        SchemaLoader schemaLoader = new(
            layoutFileConnection,
            layoutStore,
            schemaStore,
            bonSerializerContext.SourceGenerationContext,
            writeGuidAsByteArray);

        var foundNewLayouts = await schemaLoader.RunAsync().ConfigureAwait(false);
        writerStore.AddNativeWriters();
        deserializerStore.AddNativeReaders();
        bonSerializerContext.SourceGenerationContext.Run(bonFacade);

        if (selfContained)
        {
            // The layout IDs have no meaning outside of this serializer. Without this, a message that needs a layout file would be
            // read with the wrong layouts. The schemas of the types keep their members.
            layoutStore.Clear();
            foundNewLayouts = false;
        }

        return new BonSerializer(
            layoutStore,
            writerStore,
            layoutFileConnection,
            deserializerStore,
            schemaStore,
            foundNewLayouts,
            selfContained,
            maxCollisions);
    }

    /// <summary>
    /// Loads the latest layouts from the storage.
    /// If the entity tag hasn't changed, the layout file contents are not downloaded.
    /// </summary>
    public async Task LoadLatestLayoutsAsync()
    {
        await _layoutFileConnection.LoadLatestLayoutsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// The number of layouts that are known.
    /// </summary>
    public int LayoutCount => _layoutStore.Count;

    /// <summary>
    /// Returns the schema for the provided type.
    /// </summary>
    internal Schema GetSchema(Type type) => _schemaStore.GetOrAddSchema(type);

    /// <summary>
    /// The number of cached deserializers.
    /// </summary>
    internal int DeserializerCount => _deserializerStore.DeserializerCount;

    internal IEnumerable<Layout> KnownLayouts => _layoutStore.Layouts;
}
