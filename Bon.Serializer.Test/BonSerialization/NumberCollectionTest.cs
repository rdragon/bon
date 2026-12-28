using System.IO.Compression;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// The numbers in a collection are read and written all at once.
/// </summary>
public sealed class NumberCollectionTest : BonSerializerTestBase
{
    private static readonly int[] Ints = Enumerable.Range(-5_000, 10_000).ToArray();
    private static readonly double[] Doubles = [0, -0.0, 1.5, double.NaN, double.PositiveInfinity, double.MinValue];

    private static readonly WithNumberLists Value = new()
    {
        Ints = [.. Ints],
        ReadOnlyInts = Ints,
        Bytes = [1, 2, 255],
        Doubles = [.. Doubles],
    };

    [Fact]
    public void RoundTrip()
    {
        var result = BonSerializer.Deserialize<WithNumberLists>(BonSerializer.Serialize(Value));

        Assert.NotNull(result);
        Assert.Equal(Value.Ints, result.Ints);
        Assert.Equal(Value.ReadOnlyInts, result.ReadOnlyInts);
        Assert.Equal(Value.Bytes, result.Bytes);
        Assert.Equal(Value.Doubles, result.Doubles);
    }

    [Fact]
    public void ReadFromStreamThatCannotSeek()
    {
        using var compressed = new MemoryStream();

        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            BonSerializer.Serialize(gzip, Value);
        }

        compressed.Position = 0;
        using var stream = new GZipStream(compressed, CompressionMode.Decompress);
        var result = BonSerializer.Deserialize<WithNumberLists>(stream);

        Assert.Equal(Value.Ints, result?.Ints);
        Assert.Equal(Value.Doubles, result?.Doubles);
    }

    [Fact]
    public void EmptyAndNull()
    {
        var result = BonSerializer.Deserialize<WithNumberLists>(BonSerializer.Serialize(new WithNumberLists { Ints = [] }));

        Assert.NotNull(result);
        Assert.Empty(result.Ints!);
        Assert.Null(result.Bytes);
    }
}

[BonObject]
public sealed class WithNumberLists
{
    [BonMember(1)] public List<int>? Ints { get; set; }
    [BonMember(2)] public IReadOnlyList<int>? ReadOnlyInts { get; set; }
    [BonMember(3)] public List<byte>? Bytes { get; set; }
    [BonMember(4)] public List<double>? Doubles { get; set; }
}
