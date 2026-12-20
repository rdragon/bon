namespace Bon.Serializer.Schemas;

internal sealed class LayoutReader(LayoutStore layoutStore, BinaryReader reader, bool allowUnknownLayoutIds)
{
    /// <summary>
    /// While reading the layouts from the storage, a schema can refer to a layout that is not yet known.
    /// Here we keep track of those schemas.
    /// Each time a new layout has been read, this list is traversed and the schemas are updated.
    /// </summary>
    private List<Schema>? _partialSchemas = null;

    public void ReadManyLayouts()
    {
        _partialSchemas = [];
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            ReadSingleLayout();
        }
    }

    private void ReadSingleLayout()
    {
        WholeNumberSerializer.Read(reader);
        var id = ReadLayoutId();

        if (id != layoutStore.Count + 1)
        {
            throw new DeserializationFailedException($"Unexpected layout ID {id}, expected {layoutStore.Count + 1}.");
        }

        var members = ReadMembers();
        var layout = new Layout(id, members);
        layoutStore.AddLayout(layout);
        FillPartialSchemas(layout);
    }

    public Schema ReadSingleSchema()
    {
        var schemaType = ReadSchemaType();

        if (schemaType.IsNativeSchema())
        {
            return Schema.GetNativeSchema(schemaType);
        }

        var schemaArguments = ReadSchemaArguments(schemaType);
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

    private IReadOnlyList<Schema> ReadSchemaArguments(SchemaType schemaType)
    {
        var count = GetSchemaArgumentsCount(schemaType);
        var schemaArguments = new Schema[count];

        for (int i = 0; i < count; i++)
        {
            schemaArguments[i] = ReadSingleSchema();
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

        return layoutStore.TryGetLayout(layoutId, out var layout) ? layout.Members : null;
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
