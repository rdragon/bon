using System.Text.Json;
using System.Text.Json.Nodes;


namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// The depth is equal to the maximum depth when writing JSON, so that all output of <see cref="BonToJson(byte[])"/> can be read.
    /// </summary>
    private static readonly JsonDocumentOptions JsonOptions = new() { MaxDepth = 1000 };

    /// <summary>
    /// Deserializes a value from a stream and then converts the value to a <see cref="JsonObject"/>.
    /// If unknown layout IDs are encountered then a <see cref="LayoutNotFoundException"/> is thrown.
    /// </summary>
    public JsonObject BonToJson(Stream stream)
    {
        var reader = new BonReader(stream);
        var result = BonToJson(reader);
        reader.ReturnUnreadBytes();
        return result;
    }

    /// <summary>
    /// Deserializes a value from a byte array and then converts the value to a JSON string.
    /// If unknown layout IDs are encountered then a <see cref="LayoutNotFoundException"/> is thrown.
    /// Call <see cref="LoadLatestLayoutsAsync"/> first to make sure that layouts that were added to the storage
    /// by other serializers are known.
    /// If the JSON would be nested more than 1000 levels deep then a <see cref="DeserializationFailedException"/> is thrown.
    /// </summary>
    public string BonToJson(byte[] bytes)
    {
        var reader = new BonReader(bytes);
        var result = BonToJson(reader);
        RequireEnd(reader);

        try
        {
            return result.ToJsonString();
        }
        catch (InvalidOperationException)
        {
            // The only cause is the maximum depth of .NET, because the numbers that JSON does not support have been converted to strings.
            throw new DeserializationFailedException("The data is nested too deeply to write it as JSON text.");
        }
    }

    private JsonObject BonToJson(BonReader reader)
    {
        var schema = ReadSchema(reader, out var layouts);

        var result = new JsonObject
        {
            ["body"] = BonToJsonDeserializer.Deserialize(reader, schema),
            ["schema"] = SchemaJsonSerializer.Write(schema),
        };

        if (layouts is not null)
        {
            result["layouts"] = SchemaJsonSerializer.WriteLayouts(layouts);
        }

        return result;
    }

    /// <summary>
    /// The reverse of <see cref="BonToJson(Stream)"/>.
    /// If unknown layout IDs are encountered then a <see cref="LayoutNotFoundException"/> is thrown.
    /// </summary>
    public void JsonToBon(Stream stream, JsonObject jsonObject)
    {
        using var writer = new BonWriter(stream);
        JsonToBon(writer, jsonObject);
        writer.Flush();
    }

    /// <summary>
    /// The reverse of <see cref="BonToJson(byte[])"/>.
    /// </summary>
    public byte[] JsonToBon(string json)
    {
        using var writer = new BonWriter();
        var jsonNode = JsonNode.Parse(json, documentOptions: JsonOptions) ?? throw new ArgumentException("Parsing returned null");
        JsonToBon(writer, jsonNode.AsObject());

        return writer.ToArray();
    }

    private void JsonToBon(BonWriter writer, JsonObject jsonObject)
    {
        var schemaJson = jsonObject.GetPropertyValue("schema");
        var layoutsJson = jsonObject["layouts"];
        var serializer = new SchemaJsonSerializer(_layoutStore);
        var schema = layoutsJson is null ? serializer.Read(schemaJson) : serializer.ReadSelfContained(schemaJson, layoutsJson);
        var body = jsonObject["body"];
        writer.Write(LayoutWriter.CreateHeader(schema, selfContained: layoutsJson is not null));
        JsonToBonSerializer.Serialize(writer, body, schema);
    }
}
