namespace Bon.Serializer.Deserialization;

public delegate T Read<out T>(BonInput input);

/// <summary>
/// Reads as many values as fit in <paramref name="elements"/>.
/// </summary>
public delegate void ReadElements<T>(BonInput input, Span<T> elements);

public readonly struct BonInput
{
    public BonReader Reader { get; }

    internal BonInput(BonReader reader)
    {
        Reader = reader;
    }
}
