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
    /// If unknown layout IDs are encountered then an exception is thrown.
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
    /// If unknown layout IDs are encountered then an exception is thrown. Call <see cref="LoadLatestLayoutsAsync"/> first
    /// to make sure that layouts that were added to the storage by other serializers are known.
    /// </summary>
    public string BonToJson(byte[] bytes)
    {
        var reader = new BonReader(bytes);
        var result = BonToJson(reader);
        RequireEnd(reader);
        return result.ToJsonString();
    }

    private JsonObject BonToJson(BonReader reader)
    {
        var schema = ReadSchema(reader);

        return new JsonObject
        {
            ["body"] = BonToJsonDeserializer.Deserialize(reader, schema),
            ["schema"] = SchemaJsonSerializer.Write(schema),
        };
    }

    /// <summary>
    /// The reverse of <see cref="BonToJson(Stream)"/>.
    /// If unknown layout IDs are encountered then an exception is thrown.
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
        var schema = new SchemaJsonSerializer(_layoutStore).Read(jsonObject.GetPropertyValue("schema"));
        var body = jsonObject["body"];
        WriteSchema(writer, schema);
        JsonToBonSerializer.Serialize(writer, body, schema);
    }
}
