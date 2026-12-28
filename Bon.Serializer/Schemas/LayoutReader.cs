using System.Diagnostics.CodeAnalysis;

namespace Bon.Serializer.Schemas;

internal sealed class LayoutReader(LayoutStore layoutStore, BonReader reader, bool allowUnknownLayoutIds)
{
    /// <summary>
    /// The maximum depth of arrays and tuples inside each other. No real type comes close to this.
    /// Without a limit a message of a few kilobytes could cause a stack overflow, which terminates the process.
    /// All code that follows the schema arguments of a schema can use recursion because of this limit.
    /// </summary>
    public const int MaxSchemaDepth = 100;

    /// <summary>
    /// While reading the layouts from the storage, a schema can refer to a layout that is not yet known.
    /// Here we keep track of those schemas.
    /// Each time a new layout has been read, this list is traversed and the schemas are updated.
    /// </summary>
    private List<Schema>? _partialSchemas = null;

    /// <summary>
    /// The layouts that have been read by <see cref="ReadManyLayouts"/> but are not yet added to the layout store.
    /// They are only added once all layouts have been read successfully, so that a failure leaves the store untouched
    /// and other threads never see layouts that are later discarded.
    /// Null while reading the schema of a message, because this list would be an extra allocation for every message.
    /// </summary>
    private List<Layout>? _stagedLayouts = null;

    /// <summary>
    /// The number of layouts in the layout store when reading started.
    /// </summary>
    private int _storeCount;

    /// <summary>
    /// Reads all layouts from the reader. The layouts are added to the layout store only if all of them could be read.
    /// If reading fails, the layout store is not modified.
    /// </summary>
    public void ReadManyLayouts()
    {
        _partialSchemas = [];
        _stagedLayouts = [];
        _storeCount = layoutStore.Count;

        while (reader.RemainingCount > 0)
        {
            ReadSingleLayout();
        }

        layoutStore.AddLayouts(_stagedLayouts);
        _stagedLayouts = null;
    }

    private void ReadSingleLayout()
    {
        WholeNumberSerializer.Read(reader);
        var id = ReadLayoutId();

        var expectedId = _storeCount + _stagedLayouts!.Count + 1;

        if (id != expectedId)
        {
            throw new DeserializationFailedException($"Unexpected layout ID {id}, expected {expectedId}.");
        }

        var members = ReadMembers();
        var layout = new Layout(id, members);
        _stagedLayouts.Add(layout);
        FillPartialSchemas(layout);
    }

    public Schema ReadSingleSchema() => ReadSingleSchema(1);

    private Schema ReadSingleSchema(int depth)
    {
        if (depth > MaxSchemaDepth)
        {
            throw new DeserializationFailedException($"The schema is nested too deeply. The maximum depth is {MaxSchemaDepth}.");
        }

        var schemaType = ReadSchemaType();

        if (schemaType.IsNativeSchema())
        {
            return Schema.GetNativeSchema(schemaType);
        }

        var schemaArguments = ReadSchemaArguments(schemaType, depth);
        var layoutId = ReadLayoutId(schemaType);
        var members = ReadMembers(schemaType, layoutId);
        var schema = Schema.Create(schemaType, schemaArguments, layoutId, members!);

        if (members is null)
        {
            _partialSchemas!.Add(schema);
        }

        return schema;
    }

    private IReadOnlyList<SchemaMember> ReadMembers()
    {
        var count = ReadInt("Member count out of range", 0, 10_000);
        var members = new SchemaMember[count];

        for (int i = 0; i < count; i++)
        {
            members[i] = ReadMember();
        }

        return members;
    }

    private SchemaMember ReadMember()
    {
        var id = ReadInt("Member ID out of range", min: 0);
        var schema = ReadSingleSchema();
        return new SchemaMember(id, schema);
    }

    private IReadOnlyList<Schema> ReadSchemaArguments(SchemaType schemaType, int depth)
    {
        var count = GetSchemaArgumentsCount(schemaType);

        if (count == 0)
        {
            return [];
        }

        var schemaArguments = new Schema[count];

        for (int i = 0; i < count; i++)
        {
            schemaArguments[i] = ReadSingleSchema(depth + 1);
        }

        return schemaArguments;
    }

    private int ReadLayoutId(SchemaType schemaType) => schemaType.IsCustomSchema() ? ReadLayoutId() : 0;

    private IReadOnlyList<SchemaMember>? ReadMembers(SchemaType schemaType, int layoutId)
    {
        if (!schemaType.IsCustomSchema())
        {
            return [];
        }

        if (!allowUnknownLayoutIds)
        {
            return layoutStore.GetLayout(layoutId).Members;
        }

        return TryGetLayout(layoutId, out var layout) ? layout.Members : null;
    }

    /// <summary>
    /// Looks up a layout in the layout store, and then in the layouts that were read but not yet added to the store.
    /// </summary>
    private bool TryGetLayout(int layoutId, [MaybeNullWhen(false)] out Layout layout)
    {
        if (layoutStore.TryGetLayout(layoutId, out layout))
        {
            return true;
        }

        var index = layoutId - _storeCount - 1;

        if (index >= 0 && index < _stagedLayouts!.Count)
        {
            layout = _stagedLayouts[index];
            return true;
        }

        layout = default;
        return false;
    }

    private void FillPartialSchemas(Layout layout)
    {
        for (int i = 0; i < _partialSchemas!.Count; i++)
        {
            if (_partialSchemas[i].LayoutId == layout.Id)
            {
                _partialSchemas[i].Members = layout.Members;
                _partialSchemas[i] = _partialSchemas[^1];
                _partialSchemas.RemoveAt(_partialSchemas.Count - 1);
                i--;
            }
        }
    }

    private int ReadLayoutId() => ReadInt("Layout ID out of range", min: 1);

    private int ReadInt(string? message, int min = int.MinValue, int max = int.MaxValue)
    {
        var value = IntSerializer.Read(reader) ?? 0;
        if (value < min || value > max)
        {
            throw new DeserializationFailedException(message ?? $"Value {value} out of range.");
        }

        return value;
    }

    private SchemaType ReadSchemaType()
    {
        var schemaType = (SchemaType)reader.ReadByte();

        if (!Enum.IsDefined(schemaType))
        {
            throw new DeserializationFailedException($"Unknown schema type {(byte)schemaType}.");
        }

        return schemaType;
    }

    private static int GetSchemaArgumentsCount(SchemaType schemaType)
    {
        return schemaType switch
        {
            SchemaType.Array => 1,
            SchemaType.Tuple2 or SchemaType.NullableTuple2 => 2,
            SchemaType.Tuple3 or SchemaType.NullableTuple3 => 3,
            _ => 0,
        };
    }
}
