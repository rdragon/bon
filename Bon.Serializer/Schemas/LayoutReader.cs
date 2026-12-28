namespace Bon.Serializer.Schemas;

internal sealed class LayoutReader(LayoutStore layoutStore, BonReader reader)
{
    /// <summary>
    /// The maximum depth of arrays and tuples inside each other. No real type comes close to this.
    /// Without a limit a message of a few kilobytes could cause a stack overflow, which terminates the process.
    /// All code that follows the schema arguments of a schema can use recursion because of this limit.
    /// </summary>
    public const int MaxSchemaDepth = 100;

    /// <summary>
    /// The custom schemas that have been read by <see cref="ReadManyLayouts"/>.
    /// A schema can refer to a layout that comes later, so these schemas receive their members when all layouts have been read.
    /// Null while reading the schema of a message. A message can only refer to layouts that are in the layout store.
    /// </summary>
    private List<Schema>? _customSchemas;

    /// <summary>
    /// Reads all layouts from the reader. The layouts are added to the layout store only if all of them could be read.
    /// So a failure leaves the store untouched and other threads never see layouts that are later discarded.
    /// </summary>
    public void ReadManyLayouts()
    {
        _customSchemas = [];
        var newLayouts = new List<Layout>();

        while (reader.RemainingCount > 0)
        {
            newLayouts.Add(ReadSingleLayout(layoutStore.Count + newLayouts.Count + 1));
        }

        FillCustomSchemas([.. layoutStore.Layouts, .. newLayouts]);
        layoutStore.AddLayouts(newLayouts);
    }

    private Layout ReadSingleLayout(int expectedId)
    {
        WholeNumberSerializer.Read(reader);
        var id = ReadLayoutId();

        if (id != expectedId)
        {
            throw new DeserializationFailedException($"Unexpected layout ID {id}, expected {expectedId}.");
        }

        return new Layout(id, ReadMembers());
    }

    private void FillCustomSchemas(Layout[] layouts)
    {
        foreach (var schema in _customSchemas!)
        {
            // This only happens if the storage is corrupt.
            if (schema.LayoutId > layouts.Length)
            {
                throw new DeserializationFailedException($"Unknown layout ID {schema.LayoutId}.");
            }

            schema.Members = layouts[schema.LayoutId - 1].Members;
        }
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

        return schemaType.IsCustomSchema() ?
            ReadCustomSchema(schemaType) :
            Schema.Create(schemaType, ReadSchemaArguments(schemaType, depth));
    }

    private Schema ReadCustomSchema(SchemaType schemaType)
    {
        var layoutId = ReadLayoutId();

        if (_customSchemas is null)
        {
            return Schema.Create(schemaType, null, layoutId, layoutStore.GetLayout(layoutId).Members);
        }

        var schema = Schema.Create(schemaType, null, layoutId);
        _customSchemas.Add(schema);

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
        var schemaArguments = new Schema[GetSchemaArgumentsCount(schemaType)];

        for (int i = 0; i < schemaArguments.Length; i++)
        {
            schemaArguments[i] = ReadSingleSchema(depth + 1);
        }

        return schemaArguments;
    }

    private int ReadLayoutId() => ReadInt("Layout ID out of range", min: 1);

    private int ReadInt(string message, int min = int.MinValue, int max = int.MaxValue)
    {
        var value = IntSerializer.Read(reader) ?? 0;
        if (value < min || value > max)
        {
            throw new DeserializationFailedException(message);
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
