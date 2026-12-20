using System.Text.Json.Nodes;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests the conversion to and from JSON of dictionaries and of containers (arrays, tuples and dictionaries) that contain other
/// containers. See <see cref="DictionaryTest"/> for the basic dictionary case.
/// </summary>
public sealed class ContainerJsonTest : BonSerializerTestBase
{
    /// <summary>
    /// Requires that the body of the JSON is as expected and that the JSON can be converted back to the original value.
    /// </summary>
    /// <param name="compareValues">
    /// Whether to also compare the deserialized value with the original value using <see cref="Assert.Equal{T}(T, T)"/>.
    /// This does not work for value tuples that contain a dictionary, because dictionaries are compared by reference there.
    /// </param>
    private void Run<T>(T value, string expectedBody, bool compareValues = true)
    {
        var bytes = Serialize(value).Bytes;

        var json = BonSerializer.BonToJson(bytes);

        Assert.Equal(expectedBody, JsonNode.Parse(json)!["body"]?.ToJsonString() ?? "null");

        var roundTripBytes = BonSerializer.JsonToBon(json);
        Assert.Equal(bytes, roundTripBytes);

        var deserialized = BonSerializer.Deserialize<T>(roundTripBytes);
        Assert.Equal(bytes, Serialize(deserialized).Bytes);

        if (compareValues)
        {
            Assert.Equal(value, deserialized);
        }
    }

    // Nullable dictionaries

    [Fact]
    public void NullableDictionary() => Run<Dictionary<string, int>?>(new() { ["a"] = 1 }, "[[\"a\",1]]");

    [Fact]
    public void NullNullableDictionary() => Run<Dictionary<string, int>?>(null, "null");

    [Fact]
    public void EmptyNullableDictionary() => Run<Dictionary<string, int>?>([], "[]");

    [Fact]
    public void NullableDictionaryOfNullableValues() =>
        Run<Dictionary<int, int?>?>(new() { [1] = null, [2] = 3 }, "[[1,null],[2,3]]");

    [Fact]
    public void NullableReadOnlyDictionary() =>
        Run<IReadOnlyDictionary<int, string>?>(new Dictionary<int, string> { [1] = "x" }, "[[1,\"x\"]]");

    [Fact]
    public void RecordWithNullableDictionary() => Run(WithNullableDictionary, $"[[[{Int},[{Age}]]]]");

    [Fact]
    public void RecordWithNullNullableDictionary() => Run(DefaultWithNullableDictionary, "[null]");

    [Fact]
    public void RecordWithEmptyNullableDictionary() => Run(new WithNullableDictionary([]), "[[]]");

    // Nested containers

    [Fact]
    public void DictionaryOfDictionariesOfArrays() =>
        Run(
            new Dictionary<int, Dictionary<string, int[]>> { [1] = new() { ["a"] = [1, 2] }, [2] = [] },
            "[[1,[[\"a\",[1,2]]]],[2,[]]]");

    [Fact]
    public void ListOfDictionaries() =>
        Run(new List<Dictionary<string, int>> { new() { ["a"] = 5 }, new() }, "[[[\"a\",5]],[]]");

    [Fact]
    public void ArrayOfNullableDictionaries() =>
        Run<Dictionary<string, int>?[]>([new() { ["a"] = 5 }, null], "[[[\"a\",5]],null]");

    [Fact]
    public void DictionaryOfArraysOfTuples() =>
        Run(new Dictionary<string, (int, int)[]> { ["b"] = [(1, 2), (3, 4)] }, "[[\"b\",[[1,2],[3,4]]]]");

    [Fact]
    public void DictionaryOfTuple3() =>
        Run(new Dictionary<string, (int, string, bool)> { ["k"] = (1, "x", true) }, "[[\"k\",[1,\"x\",1]]]");

    [Fact]
    public void TupleWithDictionary() =>
        Run<(int, Dictionary<string, int>)>((1, new() { ["a"] = 2 }), "[1,[[\"a\",2]]]", compareValues: false);

    [Fact]
    public void TupleWithNullDictionary() => Run<(int, Dictionary<string, int>?)>((1, null), "[1,null]");

    [Fact]
    public void NullableTupleWithDictionary() =>
        Run<(int, Dictionary<string, int>)?>((1, new() { ["a"] = 2 }), "[1,[[\"a\",2]]]", compareValues: false);

    [Fact]
    public void NullNullableTupleWithDictionary() => Run<(int, Dictionary<string, int>)?>(null, "null");

    [Fact]
    public void ArrayOfArraysOfTuples() =>
        Run(new[] { new[] { (1, "a") }, [] }, "[[[1,\"a\"]],[]]");

    [Fact]
    public void ArrayOfNullableTuples() =>
        Run(new (int, int)?[] { (1, 2), null }, "[[1,2],null]");

    [Fact]
    public void DictionaryWithTupleKeys() =>
        Run(new Dictionary<(int, int), string> { [(1, 2)] = "v" }, "[[[1,2],\"v\"]]");

    [Fact]
    public void DictionaryOfRecordsAndUnions() =>
        Run(new Dictionary<string, IAnimal> { ["d"] = Dog, ["c"] = Cat }, $"[[\"d\",[{DogId},[{Age}]]],[\"c\",[{CatId},[\"{Age}\"]]]]");

    // Invalid JSON

    private string DictionaryJson => BonSerializer.BonToJson(Serialize(new Dictionary<int, string> { [1] = "a" }).Bytes);

    [Theory]
    [InlineData("[1,\"a\",3]", "Expected an array of length 2 but found an array of length 3.")]
    [InlineData("[1]", "Expected an array of length 2 but found an array of length 1.")]
    [InlineData("[]", "Expected an array of length 2 but found an array of length 0.")]
    [InlineData("null", "Expected a non-null value but found null.")]
    [InlineData("[null,\"a\"]", "Expected a non-null value but found null.")]
    public void InvalidEntryIsRejected(string entry, string expectedMessage)
    {
        var json = DictionaryJson.Replace("[1,\"a\"]", entry);

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(json));

        Assert.Equal(expectedMessage, exception.Message);
    }

    [Fact]
    public void BodyThatIsNotAnArrayIsRejected()
    {
        var json = DictionaryJson.Replace("[[1,\"a\"]]", "{}");

        Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(json));
    }

    [Fact]
    public void WrongTupleLengthInNestedContainerIsRejected()
    {
        var json = BonSerializer.BonToJson(Serialize(new Dictionary<string, (int, int)[]> { ["b"] = [(1, 2)] }).Bytes)
            .Replace("[1,2]", "[1,2,3]");

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(json));

        Assert.Equal("Expected an array of length 2 but found an array of length 3.", exception.Message);
    }
}
