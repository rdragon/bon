using System.Buffers;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Reads messages from a <see cref="ReadOnlyMemory{T}"/>. The memory is always surrounded by other bytes, which should not be read.
/// </summary>
public sealed class MemoryTest : BonSerializerTestBase
{
    private static readonly string[] Strings = ["", "a", "é", new('a', 1000), new('é', 1000)];

    public static TheoryData<string> MemoryKinds => ["Array", "NotArray"];

    [Theory, MemberData(nameof(MemoryKinds))] public void ReadInt(string kind) => Check(kind, 12345);
    [Theory, MemberData(nameof(MemoryKinds))] public void ReadClass(string kind) => Check(kind, Dog);
    [Theory, MemberData(nameof(MemoryKinds))] public void ReadStrings(string kind) => Check(kind, Strings);
    [Theory, MemberData(nameof(MemoryKinds))] public void ReadLongs(string kind) => Check(kind, new long[] { 1, long.MaxValue });

    [Theory, MemberData(nameof(MemoryKinds))]
    public void ReadOtherSchema(string kind) =>
        Assert.Equal(Cat, BonSerializer.Deserialize<Cat>(CreateMemory(kind, BonSerializer.Serialize(Dog))));

    [Theory, MemberData(nameof(MemoryKinds))]
    public void Truncated(string kind)
    {
        CheckTruncated(kind, 12345);
        CheckTruncated(kind, new string('a', 100));
        CheckTruncated(kind, new string('a', 1000));
        CheckTruncated(kind, new long[] { 1, 2 });
    }

    [Theory, MemberData(nameof(MemoryKinds))]
    public void TrailingByte(string kind)
    {
        var memory = CreateMemory(kind, [.. BonSerializer.Serialize(Dog), 0]);

        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<Dog>(memory));
    }

    [Fact]
    public void Empty() => Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<int>(ReadOnlyMemory<byte>.Empty));

    private void Check<T>(string kind, T value) =>
        Assert.Equal(value, BonSerializer.Deserialize<T>(CreateMemory(kind, BonSerializer.Serialize(value))));

    private void CheckTruncated<T>(string kind, T value)
    {
        var memory = CreateMemory(kind, BonSerializer.Serialize(value)[..^1]);

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<T>(memory));
    }

    private static ReadOnlyMemory<byte> CreateMemory(string kind, byte[] message)
    {
        // Enough bytes after the message to notice it if a reader does not stop at the end.
        byte[] bytes = [1, 2, 3, .. message, .. new byte[2000]];
        var memory = kind == "Array" ? bytes : new NotArrayMemory(bytes).Memory;

        return memory.Slice(3, message.Length);
    }

    /// <summary>
    /// Memory of which the array is not accessible, like native memory.
    /// </summary>
    private sealed class NotArrayMemory(byte[] bytes) : MemoryManager<byte>
    {
        public override Span<byte> GetSpan() => bytes;
        public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();
        public override void Unpin() => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { }
    }
}
