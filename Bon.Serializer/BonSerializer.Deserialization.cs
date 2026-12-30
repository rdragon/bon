namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// Deserializes a value from a byte array.
    /// </summary>
    public T? Deserialize<T>(byte[] bytes)
    {
        var reader = BonReader.Rent(bytes);
        var result = Deserialize<T>(reader);
        RequireEnd(reader);
        BonReader.Return(reader);
        return result;
    }

    /// <summary>
    /// Deserializes a value from a block of memory, for example a part of a byte array.
    /// The bytes are not copied first, unless the memory does not belong to an array.
    /// </summary>
    public T? Deserialize<T>(ReadOnlyMemory<byte> bytes)
    {
        var reader = BonReader.Rent(bytes);
        var result = Deserialize<T>(reader);
        RequireEnd(reader);
        BonReader.Return(reader);
        return result;
    }

    /// <summary>
    /// Deserializes a value from a stream.
    /// </summary>
    public T? Deserialize<T>(Stream stream)
    {
        var reader = BonReader.Rent(stream);
        var result = Deserialize<T>(reader);
        reader.ReturnUnreadBytes();
        BonReader.Return(reader);
        return result;
    }

    private T Deserialize<T>(BonReader reader)
    {
        var format = _messageFormatStore.Get<T>();

        // Most messages have the schema that the type currently has. Then the schema does not have to be read.
        if (reader.TrySkip(format.Header))
        {
            var read = format.Read ??= _deserializerStore.GetDeserializer<T>(format.Schema);
            return read(new BonInput(reader));
        }

        return DeserializeBody<T>(reader, ReadSchema(reader));
    }

    private T DeserializeBody<T>(BonReader reader, Schema schema)
    {
        var deserialize = _deserializerStore.GetDeserializer<T>(schema);
        var input = new BonInput(reader);
        return deserialize(input);
    }

    /// <summary>
    /// Throws if there are still bytes left.
    /// </summary>
    private static void RequireEnd(BonReader reader)
    {
        if (reader.RemainingCount > 0)
        {
            throw new DeserializationFailedException($"{reader.RemainingCount} bytes were not read.");
        }
    }

    private Schema ReadSchema(BonReader reader)
    {
        return new LayoutReader(_layoutStore, reader).ReadSingleSchema();
    }
}
