namespace Bon.Serializer.Schemas;

/// <summary>
/// This is a struct, so that nothing has to be allocated for the schema of a message.
/// </summary>
/// <param name="selfContainedLayouts">
/// Null if the layout IDs have to be written as is.
/// Otherwise the layouts receive the IDs 1, 2, 3, ... in the order in which they are first referred to. This collection receives
/// for each of these layouts a schema that has the layout. The keys are the original layout IDs.
/// </param>
/// <param name="customSchemas">Receives all custom schemas that are written, if the layout IDs do not have to be written as is.</param>
internal readonly struct LayoutWriter(
    BonWriter writer,
    OrderedDictionary<int, Schema>? selfContainedLayouts = null,
    List<Schema>? customSchemas = null)
{
    /// <summary>
    /// Returns the header of a message with the provided schema.
    /// </summary>
    /// <param name="selfContained">
    /// Whether to include the layouts. This makes no difference for a schema that does not refer to any layout.
    /// </param>
    public static byte[] CreateHeader(Schema schema, bool selfContained)
    {
        using var writer = new BonWriter();

        if (selfContained && CreateSelfContainedHeader(schema, out var customSchemas) is { } header)
        {
            if (header.Length > LayoutReader.MaxSelfContainedLength)
            {
                throw new InvalidOperationException(
                    $"The layouts are too long to include in the message. The maximum length is {LayoutReader.MaxSelfContainedLength} bytes.");
            }

            // Otherwise the message could not be read anymore after one of the types has changed.
            if (SelfContainedSchema.FindLongChain(customSchemas) is not null)
            {
                throw new InvalidOperationException(
                    $"The message can contain a chain of more than {SelfContainedSchema.MaxChainLength} structs that each only contain the next one. A class that is written as an interface or abstract class counts too.");
            }

            writer.Write(LayoutReader.SelfContainedMarker);
            IntSerializer.Write(writer, header.Length);
            writer.Write(header);
        }
        else
        {
            new LayoutWriter(writer).WriteSchema(schema);
        }

        return writer.ToArray();
    }

    /// <summary>
    /// Returns the bytes that <see cref="LayoutReader.ReadSelfContainedSchema"/> reads.
    /// Returns null if the schema does not refer to any layout.
    /// Schemas with the same structure give the same bytes, also if their layouts have different IDs.
    /// </summary>
    /// <param name="customSchemas">All custom schemas inside the schema and the layouts.</param>
    public static byte[]? CreateSelfContainedHeader(Schema schema, out List<Schema> customSchemas)
    {
        using var writer = new BonWriter();
        var layouts = new OrderedDictionary<int, Schema>();
        customSchemas = [];
        var layoutWriter = new LayoutWriter(writer, layouts, customSchemas);
        layoutWriter.WriteSchema(schema);

        // Writing the members can add more layouts.
        for (var i = 0; i < layouts.Count; i++)
        {
            layoutWriter.WriteMembers(layouts.GetAt(i).Value.Members);
        }

        return layouts.Count == 0 ? null : writer.ToArray();
    }

    public void Write(Layout layout)
    {
        WriteLayoutId(layout.Id);
        WriteMembers(layout.Members);
    }

    private void WriteMembers(IReadOnlyList<SchemaMember> members)
    {
        WriteInt(members.Count, "Member count out of range", max: 10_000);
        foreach (var member in members)
        {
            WriteInt(member.Id, "Member ID out of range", min: 0);
            WriteSchema(member.Schema);
        }
    }

    public void WriteSchema(Schema schema)
    {
        WriteSchemaType(schema.SchemaType);
        WriteSchemaArguments(schema.SchemaArguments);
        WriteLayoutId(schema);
    }

    private void WriteSchemaArguments(IReadOnlyList<Schema> schemas)
    {
        foreach (var schema in schemas)
        {
            WriteSchema(schema);
        }
    }

    private void WriteLayoutId(Schema schema)
    {
        if (!schema.IsCustom)
        {
            return;
        }

        if (selfContainedLayouts is null)
        {
            WriteLayoutId(schema.LayoutId);
            return;
        }

        customSchemas?.Add(schema);
        selfContainedLayouts.TryAdd(schema.LayoutId, schema, out var index);
        WriteLayoutId(index + 1);
    }

    private void WriteLayoutId(int layoutId)
    {
        WriteInt(layoutId, "Layout ID out of range", min: 1);
    }

    private void WriteInt(int value, string message, int min = int.MinValue, int max = int.MaxValue)
    {
        if (value < min || value > max)
        {
            throw new InvalidOperationException(message);
        }

        IntSerializer.Write(writer, value);
    }

    private void WriteSchemaType(SchemaType schemaType) => writer.Write((byte)schemaType);
}
