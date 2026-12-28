namespace Bon.Serializer.Test.BonSerialization;

public sealed class StringTest : BonSerializerTestBase
{
    public static TheoryData<string> Values =>
    [
        "",
        "a",
        string.Concat(Enumerable.Range(0, 128).Select(i => (char)i)),
        "\u007F\u0080\u00E9\u00FF",
        new string('a', 1000) + "\u00E9",
        "\u20AC and \uD83D\uDE00",
        new string('\u20AC', 5000),
        new string('a', 100_000),
    ];

    [Theory]
    [MemberData(nameof(Values))]
    public void RoundTrip(string value)
    {
        var bytes = BonSerializer.Serialize(value);
        using var stream = new MemoryStream();
        BonSerializer.Serialize(stream, value);
        stream.Position = 0;

        Assert.Equal(bytes, stream.ToArray());
        Assert.Equal(value, BonSerializer.Deserialize<string>(bytes));
        Assert.Equal(value, BonSerializer.Deserialize<string>(stream));
    }

    /// <summary>
    /// UTF-8 cannot represent half of a surrogate pair.
    /// </summary>
    [Fact]
    public void HalfOfSurrogatePairIsReplaced() =>
        Assert.Equal("a\uFFFDb", BonSerializer.Deserialize<string>(BonSerializer.Serialize("a\uD83Db")));

    [Fact]
    public void InvalidUtf8IsReplaced()
    {
        var bytes = BonSerializer.Serialize("abc");
        bytes[^2] = 0xE9;

        Assert.Equal("a\uFFFDc", BonSerializer.Deserialize<string>(bytes));
    }
}
