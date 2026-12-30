using System.Runtime.InteropServices;

namespace Bon.Serializer;

/// <summary>
/// Compares byte arrays by their contents. A dictionary with this comparer can also be searched with a span of bytes.
/// </summary>
internal sealed class ByteArrayComparer : IEqualityComparer<byte[]>, IAlternateEqualityComparer<ReadOnlySpan<byte>, byte[]>
{
    public static ByteArrayComparer Instance { get; } = new();

    public bool Equals(byte[]? x, byte[]? y) => x.AsSpan().SequenceEqual(y);

    public int GetHashCode(byte[] obj) => GetHashCode(obj.AsSpan());

    public bool Equals(ReadOnlySpan<byte> alternate, byte[] other) => alternate.SequenceEqual(other);

    // The bytes are hashed as the characters of a string, because that hash is made to resist a sender who chooses headers that all have
    // the same hash code. HashCode is not made for this. It would be about twice as fast for headers of 200 bytes or more, but not for
    // small headers.
    public int GetHashCode(ReadOnlySpan<byte> alternate)
    {
        var hash = string.GetHashCode(MemoryMarshal.Cast<byte, char>(alternate));

        // The cast leaves out the last byte if the number of bytes is odd.
        return alternate.Length % 2 == 0 ? hash : HashCode.Combine(hash, alternate[^1]);
    }

    public byte[] Create(ReadOnlySpan<byte> alternate) => alternate.ToArray();
}
