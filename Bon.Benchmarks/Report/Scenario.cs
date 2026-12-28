namespace Bon.Benchmarks.Report;

/// <summary>
/// The same operation for both serializers.
/// </summary>
internal sealed record Operation(Func<object> Bon, Func<object> MessagePack);

/// <summary>
/// A value that is serialized and deserialized by both serializers.
/// </summary>
internal sealed record Scenario(
    string Group, string Name, string Description, int BonSize, int MessagePackSize, Operation? Write, Operation Read);

internal sealed class ScenarioFactory(BonSerializer bon)
{
    public Scenario Create<T>(string group, string name, string description, T value, MessagePackSerializerOptions? options = null) =>
        Create<T, T>(group, name, description, value, options);

    /// <summary>
    /// Creates a scenario in which the value is read as another type than it was written as if <typeparamref name="TIn"/> and
    /// <typeparamref name="TOut"/> differ. The scenario then only contains the read operation.
    /// </summary>
    public Scenario Create<TIn, TOut>(
        string group, string name, string description, TIn value, MessagePackSerializerOptions? options = null)
    {
        options ??= MessagePackSerializerOptions.Default;
        var bonBytes = bon.Serialize(value);
        var messagePackBytes = MessagePackSerializer.Serialize(value, options);

        var write = new Operation(() => bon.Serialize(value), () => MessagePackSerializer.Serialize(value, options));
        var read = new Operation(() => bon.Deserialize<TOut>(bonBytes)!, () => MessagePackSerializer.Deserialize<TOut>(messagePackBytes, options)!);

        return CreateNow<TIn, TOut>(group, name, description, value, bonBytes.Length, messagePackBytes.Length, write, read);
    }

    /// <summary>
    /// Creates a scenario that uses a <see cref="MemoryStream"/> instead of a byte array.
    /// </summary>
    public Scenario CreateForStream<T>(string group, string name, string description, T value)
    {
        var output = new MemoryStream();
        var bonInput = new MemoryStream();
        var messagePackInput = new MemoryStream();
        bon.Serialize(bonInput, value);
        MessagePackSerializer.Serialize(messagePackInput, value);

        var write = new Operation(
            () => { output.Position = 0; bon.Serialize(output, value); return output; },
            () => { output.Position = 0; MessagePackSerializer.Serialize(output, value); return output; });

        var read = new Operation(
            () => { bonInput.Position = 0; return bon.Deserialize<T>(bonInput)!; },
            () => { messagePackInput.Position = 0; return MessagePackSerializer.Deserialize<T>(messagePackInput)!; });

        return CreateNow<T, T>(group, name, description, value, (int)bonInput.Length, (int)messagePackInput.Length, write, read);
    }

    private Scenario CreateNow<TIn, TOut>(
        string group, string name, string description, TIn value, int bonSize, int messagePackSize, Operation write, Operation read)
    {
        // A serializer that loses data would look fast. Two values are equal if Bon writes the same bytes for them.
        var bonResult = bon.Serialize((TOut)read.Bon());
        var messagePackResult = bon.Serialize((TOut)read.MessagePack());
        var isSameType = typeof(TIn) == typeof(TOut);

        if (!bonResult.SequenceEqual(messagePackResult) || isSameType && !bonResult.SequenceEqual(bon.Serialize(value)))
        {
            throw new InvalidOperationException($"The serializers do not return the same value for '{name}'.");
        }

        return new(group, name, description, bonSize, messagePackSize, isSameType ? write : null, read);
    }
}
