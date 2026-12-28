namespace Bon.Serializer.Deserialization;

public delegate T Read<out T>(BonInput input);

public readonly struct BonInput
{
    public BonReader Reader { get; }

    internal BonInput(BonReader reader)
    {
        Reader = reader;
    }
}

internal readonly struct BonOutput(BonWriter writer, BonSerializerOptions? options)
{
    public BonWriter Writer { get; } = writer;
    public BonSerializerOptions? Options { get; } = options;
}
