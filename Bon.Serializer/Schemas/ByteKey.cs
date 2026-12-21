namespace Bon.Serializer.Schemas;

/// <summary>
/// A byte array with value equality, so that it can be used as a dictionary key.
/// </summary>
internal sealed class ByteKey(byte[] bytes)
{
    private readonly int _hash = ComputeHash(bytes);
    private readonly byte[] _bytes = bytes;

    public override bool Equals(object? obj)
    {
        return obj is ByteKey other && other._hash == _hash && other._bytes.SequenceEqual(_bytes);
    }

    public override int GetHashCode()
    {
        return _hash;
    }

    // Fowler–Noll–Vo hash function
    private static int ComputeHash(byte[] bytes)
    {
        const uint fnvPrime = 16777619;
        uint hash = 2166136261;

        foreach (var b in bytes)
            hash = (hash ^ b) * fnvPrime;

        return (int)hash;
    }
}
