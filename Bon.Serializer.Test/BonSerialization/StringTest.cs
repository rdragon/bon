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
    /// The number of bytes comes before the text and takes up one to three bytes itself.
    /// The lengths are close to where that changes, or to where the writer uses another method.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void EncodeLengths(int bytesPerCharacter)
    {
        var character = "a\u00E9\u20AC"[bytesPerCharacter - 1];

        foreach (var limit in new[] { 42, 128, 1 << 14 })
        {
            foreach (var length in new[] { limit / bytesPerCharacter, limit })
            {
                for (var i = length - 2; i <= length + 2; i++)
                {
                    var value = new string(character, i);
                    using var stream = new MemoryStream();
                    using var binaryWriter = new BinaryWriter(stream);
                    binaryWriter.Write(value);
                    var bytes = BonSerializer.Serialize(value);

                    Assert.Equal(stream.ToArray(), bytes[^(int)stream.Length..]);
                    Assert.Equal(value, BonSerializer.Deserialize<string>(bytes));
                }
            }
        }
    }

    /// <summary>
    /// UTF-8 cannot represent half of a surrogate pair.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(20_000)]
    public void HalfOfSurrogatePairIsReplaced(int length)
    {
        var text = new string('x', length);

        Assert.Equal(text + "\uFFFDb\uFFFD", BonSerializer.Deserialize<string>(BonSerializer.Serialize(text + "\uD83Db\uD83D")));
    }

    [Fact]
    public void InvalidUtf8IsReplaced()
    {
        var bytes = BonSerializer.Serialize("abc");
        bytes[^2] = 0xE9;

        Assert.Equal("a\uFFFDc", BonSerializer.Deserialize<string>(bytes));
    }
}
