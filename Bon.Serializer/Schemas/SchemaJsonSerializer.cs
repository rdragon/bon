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

    public static JsonNode? Write(Schema schema) => JsonSerializer.SerializeToNode(Convert(schema), Options);

    public Schema Read(JsonNode? jsonNode) => Convert(ReadNow(jsonNode));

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
            layoutStore.GetSchema(schemaType, serializableSchema.LayoutId ?? 0) :
            Schema.Create(schemaType, schemaArguments);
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

        return schemaArguments.Select(Convert).ToArray();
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
