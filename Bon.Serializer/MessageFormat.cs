namespace Bon.Serializer;

/// <summary>
/// Everything that is needed to write a message with a value of type <typeparamref name="T"/>, and to read a message that was written
/// with the same schema. It only takes a single lookup to find this.
/// </summary>
/// <param name="schema">The schema that is used when serializing a value of type <typeparamref name="T"/>.</param>
/// <param name="selfContained">Whether the header contains the layouts.</param>
internal sealed class MessageFormat<T>(Schema schema, bool selfContained)
{
    public Schema Schema { get; } = schema;

    /// <summary>
    /// The first bytes of the message, which contain the schema.
    /// </summary>
    // This throws if the message cannot contain the layouts, because they are too long or contain a long chain of structs. Also if the
    // format is only needed to read a message that was written as another type. Accepted, because no real type has such layouts, the error
    // is clear, and a serializer with a layout file can still read the message.
    public byte[] Header { get; } = LayoutWriter.CreateHeader(schema, selfContained);

    /// <summary>
    /// Writes the body. Null until the first value is serialized.
    /// </summary>
    public Action<BonWriter, T>? Write { get; set; }

    /// <summary>
    /// Reads the body. Null until the first message that starts with <see cref="Header"/> is deserialized.
    /// </summary>
    public Read<T>? Read { get; set; }

    /// <summary>
    /// The methods that read the body of messages that contain the layouts themselves.
    /// The keys are the bytes from <see cref="LayoutReader.ReadSelfContainedHeader"/>. These can be looked up without copying them.
    /// </summary>
    // If two threads create this at the same time then only a cached method is lost.
    public ConcurrentDictionary<byte[], Read<T>> SelfContainedReaders => field ??= new(ByteArrayComparer.Instance);
}
