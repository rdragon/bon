namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// A negative element count is rejected before anything is allocated, and so is a count that gives the collections in a message together
/// more elements than there are bytes.
/// A too large count fails with an <see cref="EndOfStreamException"/>, like any other truncated data. A negative count fails
/// with a <see cref="DeserializationFailedException"/>.
/// </summary>
public sealed class InvalidCountTest : BonSerializerTestBase
{
    private const int HugeCount = 1_000_000_000;

    [Fact] public void ArrayTooLarge() => Fails<int[]>(Serialize(System.Array.Empty<int>()), HugeCount);
    [Fact] public void ListTooLarge() => Fails<List<int>>(Serialize(System.Array.Empty<int>()), HugeCount);
    [Fact] public void ByteArrayTooLarge() => Fails<byte[]>(Serialize(System.Array.Empty<byte>()), HugeCount);
    [Fact] public void DictionaryTooLarge() => Fails<Dictionary<int, int>>(Serialize(new Dictionary<int, int>()), HugeCount);
    [Fact] public void GuidTooLarge() => Fails<Guid>(Serialize(System.Array.Empty<byte>()), HugeCount);

    [Fact] public void NegativeArrayCount() => FailsNegative<int[]>(Serialize(System.Array.Empty<int>()));
    [Fact] public void NegativeDictionaryCount() => FailsNegative<Dictionary<int, int>>(Serialize(new Dictionary<int, int>()));

    [Fact] public void CountOneByteTooLarge() => Fails<int[]>(Serialize(System.Array.Empty<int>()), 1);

    // There is a byte for each element, but not enough bytes for each int.
    [Fact]
    public void FewerBytesThanElementsNeed()
    {
        var bytes = WithCount(Serialize(System.Array.Empty<int>()), 7).Concat(new byte[7]).ToArray();

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<int[]>(bytes));
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<List<int>>(bytes));
    }

    [Fact]
    public void NothingIsAllocatedIfThereAreFewerBytesThanElementsNeed()
    {
        const int Count = 1_000_000;
        var bytes = WithCount(Serialize(System.Array.Empty<long>()), Count).Concat(new byte[Count]).ToArray();

        RequireFailureWithoutAllocation<long[]>(bytes, Count);
        RequireFailureWithoutAllocation<List<long>>(bytes, Count);
    }

    private void RequireFailureWithoutAllocation<T>(byte[] bytes, int maxAllocatedBytes) =>
        RequireFailureWithoutAllocation(() => BonSerializer.Deserialize<T>(bytes), maxAllocatedBytes);

    private static EndOfStreamException RequireFailureWithoutAllocation(Func<object?> action, int maxAllocatedBytes)
    {
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var exception = Assert.Throws<EndOfStreamException>(action);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, 0, maxAllocatedBytes);

        return exception;
    }

    // Without the limit the data is truncated, which gives the same type of exception but another message.
    private static void RequireRejectedCount(Func<object?> action) =>
        Assert.StartsWith("There are not enough bytes for a collection", RequireFailureWithoutAllocation(action, 10_000_000).Message);

    /// <summary>
    /// Every array claims almost all remaining bytes, and is the first element of the array before it. Without a limit for all arrays
    /// together this would allocate 8 bytes per claimed element for every level, so 800 MB.
    /// </summary>
    [Fact]
    public void NestedCountsAreAddedUp()
    {
        const int Length = 1_000_000;
        const int Depth = 100;

        using var writer = new BonWriter();
        writer.Write(BonSerializer.Serialize<NestedArrays?>(null)[..^1]);

        for (var i = 0; i < Depth; i++)
        {
            writer.Write(NOT_NULL);
            IntSerializer.Write(writer, Length - 10 * Depth);
        }

        byte[] bytes = [.. writer.ToArray(), .. Enumerable.Repeat(NULL, Length)];

        RequireRejectedCount(() => BonSerializer.Deserialize<NestedArrays>(bytes));
        RequireRejectedCount(() => BonSerializer.Deserialize<int>(bytes));

        // The same for a stream that is read in blocks.
        using var stream = new BufferedStream(new MemoryStream(bytes));
        RequireRejectedCount(() => BonSerializer.Deserialize<NestedArrays>(stream));
    }

    /// <summary>
    /// The arrays have exactly as many elements as there are bytes after the first count.
    /// </summary>
    [Fact]
    public void NestedArraysWithoutOtherBytesAreAccepted()
    {
        byte[][] value = [[], [], []];

        Assert.Equal(value, BonSerializer.Deserialize<byte[][]>(Serialize(value)));
        Assert.Equal(value, BonSerializer.Deserialize<byte[][]>(new BufferedStream(new MemoryStream(Serialize(value)))));
    }

    /// <summary>
    /// The first count claims all remaining bytes, so no other collection can have elements.
    /// </summary>
    [Fact]
    public void NestedCountIsRejectedIfAllBytesAreClaimed()
    {
        var bytes = WithCount(Serialize(System.Array.Empty<byte[]>()), 3).Concat(new byte[] { 1, 7, 0 }).ToArray();

        RequireRejectedCount(() => BonSerializer.Deserialize<byte[][]>(bytes));
        RequireRejectedCount(() => BonSerializer.Deserialize<byte[][]>(new BufferedStream(new MemoryStream(bytes))));
    }

    [Fact]
    public void CountThatFitsIsAccepted()
    {
        var bytes = WithCount(Serialize(System.Array.Empty<byte>()), 2).Concat(new byte[] { 7, 8 }).ToArray();

        Assert.Equal(new byte[] { 7, 8 }, BonSerializer.Deserialize<byte[]>(bytes));
    }

    // A type without members is still written as one byte (see format.md), so the count check does not reject collections of them.

    [Fact]
    public void ArrayOfEmptyStructsIsAccepted() =>
        Assert.Equal(3, BonSerializer.Deserialize<EmptyStruct[]>(Serialize(new EmptyStruct[3]))!.Length);

    [Fact]
    public void ListOfEmptyClassesIsAccepted() =>
        Assert.Equal(3, BonSerializer.Deserialize<List<EmptyClass>>(Serialize(new List<EmptyClass> { EmptyClass, EmptyClass, EmptyClass }))!.Count);

    [Fact]
    public void GeneratedReaderRejectsHugeCount()
    {
        var bytes = WithCount(Serialize(DefaultWithArray), HugeCount);

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<WithArray>(bytes));
    }

    [Fact]
    public void SkipperRejectsHugeCount()
    {
        // The array is skipped because EmptyClass has no members. The message schema differs, so the skipper is used.
        var bytes = WithCount(Serialize(DefaultWithArray), HugeCount);

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<EmptyClass>(bytes));
    }

    [Fact]
    public void DescribeRejectsHugeCount()
    {
        var bytes = WithCount(Serialize(System.Array.Empty<int>()), HugeCount);

        Assert.EndsWith(
            $"Error   There are not enough bytes for a collection with {HugeCount} elements.{Environment.NewLine}",
            BonSerializer.Describe(bytes));
    }

    [Theory]
    [InlineData(new byte[] { 0x81, 0x80, 0x80, 0x80, 0x10 })] // 2^32 + 1
    [InlineData(new byte[] { 0x81, 0x80, 0x80, 0x80, 0x08 })] // 2^31 + 1
    [InlineData(new byte[] { 0x81, 0x80, 0x80, 0x80, 0x80, 0x00 })] // More than five bytes.
    public void InvalidStringLength(byte[] length)
    {
        // The final byte is the length of the empty string.
        byte[] bytes = [.. Serialize("")[..^1], .. length, (byte)'a'];

        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<string>(bytes));
    }

    [Fact]
    public void StringTooLarge()
    {
        byte[] bytes = [.. Serialize("")[..^1], 0xFF, 0xFF, 0xFF, 0xFF, 0x07, (byte)'a']; // 2^31 - 1

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<string>(bytes));
    }

    private byte[] Serialize<T>(T value) => BonSerializer.Serialize(value);

    private void FailsNegative<T>(byte[] bytesWithEmptyCollection) =>
        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<T>(WithCount(bytesWithEmptyCollection, -1)));

    private void Fails<T>(byte[] bytesWithEmptyCollection, int count) =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<T>(WithCount(bytesWithEmptyCollection, count)));

    /// <summary>
    /// Replaces the final byte, which is the element count 0 of an empty collection, by the provided count.
    /// </summary>
    private byte[] WithCount(byte[] bytesWithEmptyCollection, int count) =>
        [.. bytesWithEmptyCollection[..^1], .. GetCompactIntBytes(count)];
}

[BonObject]
public sealed class NestedArrays
{
    [BonMember(1)] public NestedArrays?[]? Children { get; set; }
}
