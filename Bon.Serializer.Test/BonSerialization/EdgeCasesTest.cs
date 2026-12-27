using System.Text.Json.Nodes;

namespace Bon.Serializer.Test.BonSerialization;

public sealed class EdgeCasesTest : BonSerializerTestBase
{
    [Fact]
    public void JaggedArrayRoundTrip()
    {
        int[][] values = [[1, 2], [], [3]];

        Assert.Equal(values, Serialize(new WithJaggedArray(values)).DeserializeFast<WithJaggedArray>()!.Values);
        Assert.Equal(values, Serialize(values).DeserializeSlow<int[][]>());
    }

    [Fact]
    public void JaggedByteArrayRoundTrip()
    {
        byte[]?[]?[] values = [[[1, 2], null], null, []];

        Assert.Equal(values, Serialize(new WithJaggedByteArray(values)).DeserializeFast<WithJaggedByteArray>()!.Values);
    }

    [Fact]
    public void KeywordMembersRoundTrip()
    {
        var result = Serialize(new WithKeywordMembers { @class = 3, @event = "a" }).DeserializeFast<WithKeywordMembers>()!;

        Assert.Equal(3, result.@class);
        Assert.Equal("a", result.@event);
    }

    [Fact] public void NestedGenericClassRoundTrip() => RoundTripFast(new WithNestedGenericClass(new Outer.Inner<int>(Int)));

    // JSON

    [Fact]
    public void NullDecimalToJsonAndBack()
    {
        var json = BonSerializer.BonToJson(BonSerializer.Serialize<decimal?>(null));

        Assert.Null(JsonNode.Parse(json)!["body"]);
        Assert.Null(BonSerializer.Deserialize<decimal?>(BonSerializer.JsonToBon(json)));
    }

    /// <summary>
    /// The JSON object is not converted to text in between, so the numbers keep the type they were created with.
    /// </summary>
    [Fact]
    public void JsonObjectRoundTripWithoutText()
    {
        Run(Float); Run(NullableFloat); Run(Double); Run(NullableDouble); Run(float.NaN); Run(Decimal); Run(NullableDecimal);
        Run(Byte); Run(SByte); Run(Short); Run(UShort); Run(Int); Run(UInt); Run(Long); Run(ULong); Run(Char); Run(NullableInt);
        Run(NullableULong); Run(String); Run(Dog); Run(IAnimal); Run(Tuple3); Run(NullableTuple2);

        void Run<T>(T value)
        {
            var jsonObject = BonSerializer.BonToJson(new MemoryStream(BonSerializer.Serialize(value)));
            var stream = new MemoryStream();
            BonSerializer.JsonToBon(stream, jsonObject);

            Assert.Equal(value, BonSerializer.Deserialize<T>(stream.ToArray()));
        }
    }

    [Fact]
    public void DeeplyNestedValueToJsonAndBack()
    {
        Turtle? turtle = null;

        for (var i = 0; i < 200; i++)
        {
            turtle = new Turtle(i, turtle);
        }

        var json = BonSerializer.BonToJson(BonSerializer.Serialize(turtle));

        Assert.Equal(turtle, BonSerializer.Deserialize<Turtle>(BonSerializer.JsonToBon(json)));
    }

    [Fact] public void MultidimensionalArrayFails() => SerializationFailure(new int[1, 1]);

    [Fact]
    public void UnsupportedCollectionsFail()
    {
        SerializationFailure(new SortedSet<int> { 1 });
        SerializationFailure(new Queue<int>());
        SerializationFailure(new SortedDictionary<int, int> { [1] = 1 });
        SerializationFailure(new List<Queue<int>>());
    }

    [Fact]
    public void DescribeSchemaOfNumbersReturnsTheirOwnSchema()
    {
        Assert.Equal("int", BonSerializer.DescribeSchema<int>(false));
        Assert.Equal("ulong", BonSerializer.DescribeSchema<ulong>(false));
    }
}
