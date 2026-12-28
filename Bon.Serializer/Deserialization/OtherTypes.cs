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

internal readonly struct BonOutput(BinaryWriter writer, BonSerializerOptions? options)
{
    public BinaryWriter Writer { get; } = writer;
    public BonSerializerOptions? Options { get; } = options;
}
