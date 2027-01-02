namespace Bon.Benchmarks.Report;

/// <summary>
/// The same operation for both serializers.
/// </summary>
internal sealed record Operation(Func<object> Bon, Func<object> MessagePack);

/// <summary>
/// Values that are serialized and deserialized by both serializers. Each operation uses the next value. The sizes are averages.
/// </summary>
internal sealed record Scenario(
    string Group, string Name, string Description, int BonSize, int MessagePackSize, Operation? Write, Operation Read);

/// <summary>
/// Every scenario gets the values of <see cref="ValueCycle.CreateValues"/>, see <see cref="ValueCycle{T}"/>.
/// </summary>
internal sealed class ScenarioFactory(BonSerializer bon)
{
    public Scenario Create<T>(string group, string name, string description, T[] values, MessagePackSerializerOptions? options = null) =>
        Create<T, T>(group, name, description, values, options);

    /// <summary>
    /// Creates a scenario in which the values are read as another type than they were written as if <typeparamref name="TIn"/> and
    /// <typeparamref name="TOut"/> differ. The scenario then only contains the read operation.
    /// </summary>
    public Scenario Create<TIn, TOut>(
        string group, string name, string description, TIn[] values, MessagePackSerializerOptions? options = null)
    {
        options ??= MessagePackSerializerOptions.Default;
        var bonMessages = values.Select(value => bon.Serialize(value)).ToArray();
        var messagePackMessages = values.Select(value => MessagePackSerializer.Serialize(value, options)).ToArray();

        var (bonValues, messagePackValues) = (ValueCycle.Create(values), ValueCycle.Create(values));
        var write = new Operation(
            () => bon.Serialize(bonValues.Next()),
            () => MessagePackSerializer.Serialize(messagePackValues.Next(), options));

        var (bonInputs, messagePackInputs) = (ValueCycle.Create(bonMessages), ValueCycle.Create(messagePackMessages));
        var read = new Operation(
            () => bon.Deserialize<TOut>(bonInputs.Next())!,
            () => MessagePackSerializer.Deserialize<TOut>(messagePackInputs.Next(), options)!);

        return CreateNow<TIn, TOut>(
            group, name, description, values, bonMessages.Select(x => x.Length), messagePackMessages.Select(x => x.Length), write, read);
    }

    /// <summary>
    /// Creates a scenario that uses a <see cref="MemoryStream"/> instead of a byte array.
    /// </summary>
    public Scenario CreateForStream<T>(string group, string name, string description, T[] values)
    {
        var bonMessages = values.Select(value => CreateStream(stream => bon.Serialize(stream, value))).ToArray();
        var messagePackMessages = values.Select(value => CreateStream(stream => MessagePackSerializer.Serialize(stream, value))).ToArray();

        var output = new MemoryStream();
        var (bonValues, messagePackValues) = (ValueCycle.Create(values), ValueCycle.Create(values));
        var write = new Operation(
            () => { output.Position = 0; bon.Serialize(output, bonValues.Next()); return output; },
            () => { output.Position = 0; MessagePackSerializer.Serialize(output, messagePackValues.Next()); return output; });

        var (bonInputs, messagePackInputs) = (ValueCycle.Create(bonMessages), ValueCycle.Create(messagePackMessages));
        var read = new Operation(
            () => { var input = bonInputs.Next(); input.Position = 0; return bon.Deserialize<T>(input)!; },
            () => { var input = messagePackInputs.Next(); input.Position = 0; return MessagePackSerializer.Deserialize<T>(input)!; });

        return CreateNow<T, T>(
            group, name, description, values, bonMessages.Select(x => (int)x.Length), messagePackMessages.Select(x => (int)x.Length), write, read);

        static MemoryStream CreateStream(Action<MemoryStream> write)
        {
            var stream = new MemoryStream();
            write(stream);

            return stream;
        }
    }

    private Scenario CreateNow<TIn, TOut>(
        string group,
        string name,
        string description,
        TIn[] values,
        IEnumerable<int> bonSizes,
        IEnumerable<int> messagePackSizes,
        Operation write,
        Operation read)
    {
        var isSameType = typeof(TIn) == typeof(TOut);

        // A serializer that loses data would look fast. Two values are equal if Bon writes the same bytes for them.
        foreach (var value in values)
        {
            var bonResult = bon.Serialize((TOut)read.Bon());
            var messagePackResult = bon.Serialize((TOut)read.MessagePack());

            if (!bonResult.SequenceEqual(messagePackResult) || isSameType && !bonResult.SequenceEqual(bon.Serialize(value)))
            {
                throw new InvalidOperationException($"The serializers do not return the same value for '{name}'.");
            }
        }

        return new(group, name, description, GetAverage(bonSizes), GetAverage(messagePackSizes), isSameType ? write : null, read);

        static int GetAverage(IEnumerable<int> sizes) => (int)Math.Round(sizes.Average());
    }
}
