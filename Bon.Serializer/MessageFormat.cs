namespace Bon.Serializer;

/// <summary>
/// Everything that is needed to write a message with a value of type <typeparamref name="T"/>, and to read a message that was written
/// with the same schema. It only takes a single lookup to find this.
/// </summary>
/// <param name="schema">The schema that is used when serializing a value of type <typeparamref name="T"/>.</param>
internal sealed class MessageFormat<T>(Schema schema)
{
    public Schema Schema { get; } = schema;

    /// <summary>
    /// The first bytes of the message, which contain the schema.
    /// </summary>
    public byte[] Header { get; } = CreateHeader(schema);

    /// <summary>
    /// Writes the body. Null until the first value is serialized.
    /// </summary>
    public Action<BonWriter, T>? Write { get; set; }

    /// <summary>
    /// Reads the body. Null until the first message that starts with <see cref="Header"/> is deserialized.
    /// </summary>
    public Read<T>? Read { get; set; }

    private static byte[] CreateHeader(Schema schema)
    {
        using var writer = new BonWriter();
        new LayoutWriter(writer).WriteSchema(schema);

        return writer.ToArray();
    }
}
