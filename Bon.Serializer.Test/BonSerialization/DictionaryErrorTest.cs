namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests what happens when something that is not a dictionary is deserialized as a dictionary, and the other way around.
/// A dictionary is serialized as an array of key/value tuples, see <see cref="DictionaryTest"/>.
/// Whatever can't be converted is deserialized as the default value (here: null).
/// </summary>
public sealed class DictionaryErrorTest : BonSerializerTestBase
{
    private byte[] PairsBytes => Serialize(new Dictionary<int, string> { [1] = "a", [2] = "b" }).Bytes;

    // The source schema is not an array of tuples.

    [Fact]
    public void IntIsNotADictionary() => Assert.Null(BonSerializer.Deserialize<Dictionary<int, int>>(Serialize(5).Bytes));

    [Fact]
    public void StringIsNotADictionary() => Assert.Null(BonSerializer.Deserialize<Dictionary<int, int>>(Serialize("x").Bytes));

    [Fact]
    public void RecordIsNotADictionary() => Assert.Null(BonSerializer.Deserialize<Dictionary<int, int>>(Serialize(WithInt70).Bytes));

    [Fact]
    public void ArrayOfIntsIsNotADictionary() =>
        Assert.Null(BonSerializer.Deserialize<Dictionary<int, int>>(Serialize(new[] { 1, 2 }).Bytes));

    [Fact]
    public void ArrayOfTuple3IsNotADictionary() =>
        Assert.Null(BonSerializer.Deserialize<Dictionary<int, int>>(Serialize(new[] { (1, 2, 3) }).Bytes));

    [Fact]
    public void ArrayOfArraysIsNotADictionary() =>
        Assert.Null(BonSerializer.Deserialize<Dictionary<int, int>>(Serialize(new[] { new[] { 1, 2 } }).Bytes));

    [Fact]
    public void RecordWithDictionaryMemberIsNotADictionary() =>
        Assert.Null(BonSerializer.Deserialize<Dictionary<int, Dog>>(Serialize(WithDictionary).Bytes));

    // The target type is not a supported dictionary.

    [Fact]
    public void SortedDictionaryCannotBeCreated()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => BonSerializer.Deserialize<SortedDictionary<int, string>>(PairsBytes));

        Assert.Contains("No schema for type", exception.Message);
    }

    [Fact]
    public void GenericTypeWithTwoTypeArgumentsThatIsNotADictionaryFails()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.Deserialize<ILookup<int, string>>(PairsBytes));

        Assert.Contains("No schema for type", exception.Message);
    }

    [Fact]
    public void DictionaryIsNotATuple2() => Assert.Equal((0, (string?)null), BonSerializer.Deserialize<(int, string?)>(PairsBytes));

    [Fact]
    public void DictionaryIsNotATuple3() => Assert.Equal((0, (string?)null, false), BonSerializer.Deserialize<(int, string?, bool)>(PairsBytes));

    [Fact]
    public void DictionaryIsNotANullableTuple2() => Assert.Null(BonSerializer.Deserialize<(int, string)?>(PairsBytes));

    [Fact]
    public void DictionaryIsNotARecord() => Assert.Null(BonSerializer.Deserialize<Dog>(PairsBytes));

    [Fact]
    public void TypeWithOneTypeArgumentIsNotADictionary() =>
        Assert.Equal(2, BonSerializer.Deserialize<List<(int, string)>>(PairsBytes)!.Count);

    [Fact]
    public void DictionaryCanBeReadAsKeyValuePairs() =>
        Assert.Equal(
            [KeyValuePair.Create(1, "a"), KeyValuePair.Create(2, "b")],
            BonSerializer.Deserialize<KeyValuePair<int, string>[]>(PairsBytes));

    // The target key and value types do not match the source.

    [Fact]
    public void ValuesThatCannotBeConvertedAreDefault() =>
        Assert.Equal(new Dictionary<int, Dog?> { [1] = null, [2] = null }, BonSerializer.Deserialize<Dictionary<int, Dog?>>(PairsBytes));

    [Fact]
    public void KeysAreConverted() =>
        Assert.Equal(new Dictionary<string, string> { ["1"] = "a", ["2"] = "b" }, BonSerializer.Deserialize<Dictionary<string, string>>(PairsBytes));

    [Fact]
    public void KeysThatCannotBeConvertedAreDefaultAndCollapse() =>
        Assert.Equal(new Dictionary<Guid, string> { [Guid.Empty] = "b" }, BonSerializer.Deserialize<Dictionary<Guid, string>>(PairsBytes));

    [Fact]
    public void ValuesAreConverted() =>
        Assert.Equal(new Dictionary<int, long> { [1] = 7 }, BonSerializer.Deserialize<Dictionary<int, long>>(Serialize(new Dictionary<int, int> { [1] = 7 }).Bytes));

    // A null key.

    [Fact]
    public void NullKeyFails()
    {
        var bytes = Serialize(new (string?, int)[] { ("a", 1), (null, 2) }).Bytes;

        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<Dictionary<string, int>>(bytes));

        Assert.Equal("A dictionary key is null.", exception.Message);
    }

    [Fact]
    public void NullTupleFailsIfTheDefaultKeyIsNull()
    {
        var bytes = Serialize(new (string, int)?[] { ("a", 1), null }).Bytes;

        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<Dictionary<string, int>>(bytes));

        Assert.Equal("A dictionary key is null.", exception.Message);
    }

    [Fact]
    public void NullKeyIsFineWhenReadAsArrayOfTuples()
    {
        var bytes = Serialize(new (string?, int)[] { (null, 2) }).Bytes;

        Assert.Equal(new (string?, int)[] { (null, 2) }, BonSerializer.Deserialize<(string?, int)[]>(bytes)!);
    }

    // Edge cases of the source.

    [Fact]
    public void NullArrayIsANullDictionary() => Assert.Null(BonSerializer.Deserialize<Dictionary<int, string>>(Serialize<(int, string)[]?>(null).Bytes));

    [Fact]
    public void LaterEntriesOverwriteEarlierEntriesWithTheSameKey() =>
        Assert.Equal(
            new Dictionary<int, string> { [1] = "b" },
            BonSerializer.Deserialize<Dictionary<int, string>>(Serialize(new[] { (1, "a"), (1, "b") }).Bytes));

    [Fact]
    public void TruncatedDictionaryFails()
    {
        var bytes = PairsBytes;

        Assert.ThrowsAny<Exception>(() => BonSerializer.Deserialize<Dictionary<int, string>>(bytes[..^1]));
    }

    [Fact]
    public void ExtraBytesAfterTheDictionaryFail()
    {
        var bytes = PairsBytes.Append((byte)0).ToArray();

        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<Dictionary<int, string>>(bytes));

        Assert.Equal("1 bytes were not read.", exception.Message);
    }
}
