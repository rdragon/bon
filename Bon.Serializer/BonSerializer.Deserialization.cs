namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// Deserializes a value from a byte array.
    /// If unknown layout IDs are encountered then a <see cref="LayoutNotFoundException"/> is thrown.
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
    /// If unknown layout IDs are encountered then a <see cref="LayoutNotFoundException"/> is thrown.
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
    /// If unknown layout IDs are encountered then a <see cref="LayoutNotFoundException"/> is thrown.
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
        reader.MaxCollisions = _maxCollisions;
        var format = _messageFormatStore.Get<T>();

        // Most messages have the schema that the type currently has. Then the schema does not have to be read.
        if (reader.TrySkip(format.Header))
        {
            var read = format.Read ??= _deserializerStore.GetDeserializer<T>(format.Schema);
            return read(new BonInput(reader));
        }

        var firstByte = reader.ReadByte();

        return firstByte == LayoutReader.SelfContainedMarker ?
            DeserializeSelfContained(reader, format) :
            DeserializeBody<T>(reader, new LayoutReader(_layoutStore, reader).ReadSingleSchema(firstByte));
    }

    private T DeserializeSelfContained<T>(BonReader reader, MessageFormat<T> format)
    {
        var header = LayoutReader.ReadSelfContainedHeader(reader);
        var readers = format.SelfContainedReaders;

        if (!readers.GetAlternateLookup<ReadOnlySpan<byte>>().TryGetValue(header, out var read))
        {
            var key = header.ToArray();
            read = readers.GetOrAdd(key, _deserializerStore.GetDeserializer<T>(GetSchema(key, format.Schema)));
        }

        return read(new BonInput(reader));
    }

    /// <summary>
    /// Returns the schema of a message that contains the layouts itself.
    /// </summary>
    /// <param name="currentSchema">
    /// The schema that the requested type currently has. This is returned if it is the schema of the message, because the generated code
    /// can only be used for the current schemas.
    /// </param>
    // Only the header as a whole is compared. If only a part of the types has changed, then the generated code could still be used for the
    // other types, by using LayoutGrouper to match every layout in the message to a layout of the current types. That would make
    // reading an array of unchanged structs inside a changed class about five times as fast, and an array of objects about 20% faster.
    // It is not done because it needs more code, and because the time that LayoutGrouper needs can grow with the square of the number
    // of layouts, which the sender of a message can choose.
    private Schema GetSchema(byte[] header, Schema currentSchema) =>
        LayoutWriter.CreateSelfContainedHeader(currentSchema, out _) is { } currentHeader && header.AsSpan().SequenceEqual(currentHeader) ?
            currentSchema :
            new LayoutReader(_layoutStore, new BonReader(header)).ReadSelfContainedSchema().GetSchemaWithUniqueLayoutIds(ref _usedLayoutIdCount);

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

    /// <param name="layouts">The layouts if the message contains them, otherwise null.</param>
    private Schema ReadSchema(BonReader reader, out IReadOnlyList<Layout>? layouts)
    {
        var firstByte = reader.ReadByte();

        if (firstByte != LayoutReader.SelfContainedMarker)
        {
            layouts = null;
            return new LayoutReader(_layoutStore, reader).ReadSingleSchema(firstByte);
        }

        var header = LayoutReader.ReadSelfContainedHeader(reader).ToArray();
        var result = new LayoutReader(_layoutStore, new BonReader(header)).ReadSelfContainedSchema();
        layouts = result.Layouts;

        return result.Schema;
    }
}
