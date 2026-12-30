using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Bon.Serializer.Schemas;

/// <summary>
/// Provides methods for serializing a <see cref="Schema"/> to JSON and deserializing it back.
/// </summary>
internal sealed class SchemaJsonSerializer(LayoutStore layoutStore)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        // Every array or tuple inside another one adds an object and an array.
        MaxDepth = 2 * LayoutReader.MaxSchemaDepth,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter<SchemaType>() }
    };

    /// <summary>
    /// The custom schemas that have been read by <see cref="ReadSelfContained"/>.
    /// Null if the schemas refer to layouts in the layout store.
    /// </summary>
    private List<Schema>? _customSchemas;

    public static JsonNode? Write(Schema schema) => JsonSerializer.SerializeToNode(Convert(schema), Options);

    public Schema Read(JsonNode? jsonNode) => Convert(ReadNow(jsonNode));

    /// <summary>
    /// Writes for each layout an array with its members. The first layout has ID 1.
    /// </summary>
    public static JsonNode WriteLayouts(IReadOnlyList<Layout> layouts) =>
        new JsonArray([.. layouts.Select(layout => new JsonArray([.. layout.Members.Select(WriteMember)]))]);

    private static JsonNode WriteMember(SchemaMember member) => new JsonObject
    {
        ["Id"] = member.Id,
        ["Schema"] = Write(member.Schema),
    };

    /// <summary>
    /// Reads a schema that refers to the provided layouts.
    /// </summary>
    /// <param name="layouts">The output of <see cref="WriteLayouts"/>.</param>
    public Schema ReadSelfContained(JsonNode schemaNode, JsonNode layouts)
    {
        _customSchemas = [];
        var schema = Read(schemaNode);
        var newLayouts = layouts.AsArray().Select((members, index) => new Layout(index + 1, ReadMembers(members))).ToArray();

        return SelfContainedSchema.Create(schema, newLayouts, _customSchemas).Schema;
    }

    private SchemaMember[] ReadMembers(JsonNode? members) =>
        members is null ? [] : [.. members.AsArray().Select(member => ReadMember(member))];

    private SchemaMember ReadMember(JsonNode? member)
    {
        var jsonObject = member?.AsObject() ?? throw new DeserializationFailedException("A member of a layout is null.");

        return new(jsonObject.GetPropertyValue("Id").GetValue<int>(), Read(jsonObject.GetPropertyValue("Schema")));
    }

    private static SerializableSchema ReadNow(JsonNode? jsonNode) =>
        jsonNode?.Deserialize<SerializableSchema>(Options) ?? throw new InvalidOperationException("Invalid JSON");

    private Schema Convert(SerializableSchema serializableSchema)
    {
        var schemaType = serializableSchema.SchemaType;

        if (schemaType.IsNativeSchema())
        {
            return Schema.GetNativeSchema(schemaType);
        }

        var schemaArguments = GetSchemaArguments(serializableSchema);

        return schemaType.IsCustomSchema() ?
            GetCustomSchema(schemaType, serializableSchema.LayoutId ?? 0) :
            Schema.Create(schemaType, schemaArguments);
    }

    private Schema GetCustomSchema(SchemaType schemaType, int layoutId)
    {
        if (_customSchemas is null)
        {
            return layoutStore.GetSchema(schemaType, layoutId);
        }

        var schema = Schema.Create(schemaType, null, layoutId);
        _customSchemas.Add(schema);

        return schema;
    }

    private Schema[] GetSchemaArguments(SerializableSchema serializableSchema)
    {
        var schemaType = serializableSchema.SchemaType;
        var schemaArguments = serializableSchema.SchemaArguments ?? [];
        var expectedCount = schemaType.GetSchemaArgumentsCount();

        if (schemaArguments.Count != expectedCount)
        {
            throw new InvalidOperationException($"Expected {expectedCount} schema arguments for {schemaType} but found {schemaArguments.Count}.");
        }

        return [.. schemaArguments.Select(Convert)];
    }

    private static SerializableSchema Convert(Schema schema)
    {
        var layoutId = schema.LayoutId > 0 ? schema.LayoutId : (int?)null;
        var schemaArguments = schema.SchemaArguments.Count == 0 ? null : schema.SchemaArguments.Select(Convert).ToArray();

        return new SerializableSchema(schema.SchemaType, schemaArguments, layoutId);
    }

    // A class that can be serialized to JSON without a custom converter.
    public sealed record class SerializableSchema(
         SchemaType SchemaType,
         IReadOnlyList<SerializableSchema>? SchemaArguments,
         int? LayoutId);
}
