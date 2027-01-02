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
