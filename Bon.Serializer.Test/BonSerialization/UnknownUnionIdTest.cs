namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// The ID of an interface value does not occur in the layout of the message, so the message is corrupt.
/// This is not the same as an ID that only the reader does not know, which gives null.
/// </summary>
public sealed class UnknownUnionIdTest : BonSerializerTestBase
{
    [Fact] public void GeneratedReader() => Fails(bytes => BonSerializer.Deserialize<IAnimal>(bytes));
    [Fact] public void OtherInterface() => Fails(bytes => BonSerializer.Deserialize<IDog>(bytes));
    [Fact] public void Skipper() => Fails(bytes => BonSerializer.Deserialize<int>(bytes));
    [Fact] public void Json() => Fails(bytes => BonSerializer.BonToJson(bytes));

    [Fact]
    public void JsonToBon()
    {
        var json = BonSerializer.BonToJson(BonSerializer.Serialize<IAnimal?>(null)).Replace("\"body\":null", "\"body\":[100,[]]");

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(json));

        Assert.Equal("Unknown union ID 100.", exception.Message);
    }

    private void Fails(Action<byte[]> action)
    {
        // The body of null is a single byte, at the place of the ID.
        var bytes = BonSerializer.Serialize<IAnimal?>(null);
        bytes[^1] = 100;

        var exception = Assert.Throws<DeserializationFailedException>(() => action(bytes));

        Assert.Equal("Unknown union ID 100.", exception.Message);
    }
}
