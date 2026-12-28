namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// Deserializes a value from a byte array.
    /// </summary>
    public T? Deserialize<T>(byte[] bytes)
    {
        var reader = new BonReader(bytes);
        var result = Deserialize<T>(reader);
        if (reader.RemainingCount > 0)
        {
            throw new DeserializationFailedException($"{reader.RemainingCount} bytes were not read.");
        }
        return result;
    }

    /// <summary>
    /// Deserializes a value from a stream.
    /// </summary>
    public T? Deserialize<T>(Stream stream)
    {
        var reader = new BonReader(stream);
        var result = Deserialize<T>(reader);
        reader.ReturnUnreadBytes();
        return result;
    }

    private T Deserialize<T>(BonReader reader) => DeserializeBody<T>(reader, ReadSchema(reader));

    private T DeserializeBody<T>(BonReader reader, Schema schema)
    {
        var deserialize = _deserializerStore.GetDeserializer<T>(schema);
        var input = new BonInput(reader);
        return deserialize(input);
    }

    private Schema ReadSchema(BonReader reader)
    {
        return new LayoutReader(_layoutStore, reader, false).ReadSingleSchema();
    }
}
