using System.Text.Json.Nodes;

namespace Bon.Serializer.Test.BonSerialization;

public sealed class DictionaryTest : BonSerializerTestBase
{
    // A dictionary is serialized as an array of key/value tuples.
    // There is no separate dictionary schema type.

    private static KeyValuePair<int, Dog>[] Pairs => [KeyValuePair.Create(Int, Dog)];
    private static (int, Dog)[] Tuples => [(Int, Dog)];

    [Fact] public void DictionarySerializesLikeArrayOfKeyValuePairs() => RequireSameSerialization(Dictionary, Pairs);
    [Fact] public void DictionarySerializesLikeArrayOfTuples() => RequireSameSerialization(Dictionary, Tuples);
    [Fact] public void IDictionarySerializesLikeArrayOfTuples() => RequireSameSerialization(IDictionary, Tuples);
    [Fact] public void IReadOnlyDictionarySerializesLikeArrayOfTuples() => RequireSameSerialization(IReadOnlyDictionary, Tuples);
    [Fact] public void WithDictionarySerializesLikeWithArrayOfTuples() => RequireSameSerialization(WithDictionary, new WithArrayOfIntDogTuples(Tuples));

    [Fact] public void KeyValuePairsToDictionary() => DeserializeSlow(Pairs, Dictionary);
    [Fact] public void TuplesToDictionary() => DeserializeSlow(Tuples, Dictionary);
    [Fact] public void TuplesToIDictionary() => DeserializeSlow(Tuples, IDictionary);
    [Fact] public void TuplesToIReadOnlyDictionary() => DeserializeSlow(Tuples, IReadOnlyDictionary);
    [Fact] public void DictionaryToKeyValuePairs() => DeserializeSlow(Dictionary, Pairs);
    [Fact] public void DictionaryToTuples() => DeserializeSlow(Dictionary, Tuples);
    [Fact] public void DictionaryToList() => DeserializeSlow(Dictionary, Tuples.ToList());
    [Fact] public void DictionaryToDictionaryOfCats() => DeserializeSlow(Dictionary, DictionaryOfCats);
    [Fact] public void DictionaryToStringKeys() => DeserializeSlow(Dictionary, new Dictionary<string, Dog> { [Int.ToString()] = Dog });
    [Fact] public void EmptyDictionaryToDictionary() => DeserializeSlow(new (int, Dog)[0], DefaultDictionary);

    [Fact]
    public void LastEntryWinsIfKeysBecomeTheSame() =>
        DeserializeSlow(new Dictionary<int, int> { [300] = 1, [400] = 2 }, new Dictionary<byte, int> { [255] = 2 });

    [Fact] public void NullArrayToDictionary() => DeserializeSlow(RealDefaultKeyValuePairs, RealDefaultDictionary);

    private static KeyValuePair<int, Dog>[] RealDefaultKeyValuePairs => null!;

    [Fact]
    public void DictionaryOfDictionariesRoundTrip() =>
        RoundTripSlow(new Dictionary<int, Dictionary<string, int[]>> { [1] = new() { ["a"] = [1, 2] }, [2] = new() });

    [Fact] public void DictionaryOfNullableValuesRoundTrip() => RoundTripSlow(new Dictionary<int, int?> { [1] = null, [2] = 3 });
    [Fact] public void DictionaryOfTuplesRoundTrip() => RoundTripSlow(new Dictionary<string, (int, string)> { ["a"] = (1, "x") });
    [Fact] public void ListOfDictionariesRoundTrip() => RoundTripSlow(new List<Dictionary<string, int>> { new() { ["a"] = 5 }, new() });

    [Fact] public void NullableTuplesToDictionary() => DeserializeSlow(new (int, Dog)?[] { (Int, Dog) }, Dictionary);
    [Fact] public void NullableTuplesToIDictionary() => DeserializeSlow(new (int, Dog)?[] { (Int, Dog) }, IDictionary);
    [Fact] public void NullableTuplesToIReadOnlyDictionary() => DeserializeSlow(new (int, Dog)?[] { (Int, Dog) }, IReadOnlyDictionary);
    [Fact] public void DictionaryToNullableTuples() => DeserializeSlow(Dictionary, new (int, Dog)?[] { (Int, Dog) });

    [Fact]
    public void NullableTuplesToDictionaryWithOtherTypes() =>
        DeserializeSlow(new (int, int)?[] { (1, 2), (3, 4) }, new Dictionary<string, long> { ["1"] = 2, ["3"] = 4 });

    [Fact]
    public void NullTupleBecomesDefaultEntry() =>
        DeserializeSlow(new (int, int)?[] { (1, 2), null }, new Dictionary<int, int> { [1] = 2, [0] = 0 });

    [Fact]
    public void DescribesSchemaAsArrayOfTuples()
    {
        var expected = $"(int, Record_{GetLayoutId<Dog>()}?)[]?";

        Assert.Equal(expected, BonSerializer.DescribeSchema<Dictionary<int, Dog>>(fullSchema: false));
        Assert.Equal(expected, BonSerializer.DescribeSchema<IDictionary<int, Dog>>(fullSchema: false));
        Assert.Equal(expected, BonSerializer.DescribeSchema<IReadOnlyDictionary<int, Dog>>(fullSchema: false));
    }

    [Fact]
    public void DescribesFullSchemaAsArrayOfTuples()
    {
        var text = BonSerializer.DescribeSchema<WithDictionary>();

        Assert.Contains($"(int, Record_{GetLayoutId<Dog>()}?)[]? Member_1", text);
    }

    [Fact]
    public void NullKeyInRuntimeDeserializerFails()
    {
        var bytes = Serialize(new (string?, int)[] { (null, 1) }).Bytes;

        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<Dictionary<string, int>>(bytes));
    }

    [Fact]
    public void NullKeyInGeneratedDeserializerFails()
    {
        var json = BonSerializer.BonToJson(Serialize(WithDictionaryOfCats).Bytes);
        var jsonObject = JsonNode.Parse(json)!.AsObject();
        jsonObject["body"]![0]![0]![0] = null; // The key of the only entry.
        var bytes = BonSerializer.JsonToBon(jsonObject.ToJsonString());

        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<WithDictionaryOfCats>(bytes));
    }

#pragma warning disable CS8714 // See WithDictionaryOfNullableGuidKeys.
    [Fact]
    public void NullKeyOfNullableValueTypeInGeneratedDeserializerFails()
    {
        var value = new WithDictionaryOfNullableGuidKeys(new Dictionary<Guid?, string> { [Guid.NewGuid()] = "a" });
        var jsonObject = JsonNode.Parse(BonSerializer.BonToJson(Serialize(value).Bytes))!.AsObject();
        jsonObject["body"]![0]![0]![0] = null; // The key of the only entry.
        var bytes = BonSerializer.JsonToBon(jsonObject.ToJsonString());

        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<WithDictionaryOfNullableGuidKeys>(bytes));
    }

    [Fact]
    public void NullKeyOfNullableDecimalInGeneratedDeserializerFails()
    {
        var value = new WithDictionaryOfNullableDecimalKeys(new Dictionary<decimal?, string> { [1.5m] = "a" });
        var jsonObject = JsonNode.Parse(BonSerializer.BonToJson(Serialize(value).Bytes))!.AsObject();
        jsonObject["body"]![0]![0]![0] = null; // The key of the only entry.
        var bytes = BonSerializer.JsonToBon(jsonObject.ToJsonString());

        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<WithDictionaryOfNullableDecimalKeys>(bytes));
    }

    [Fact]
    public void NullKeyOfSpelledOutNullableDecimalInGeneratedDeserializerFails()
    {
        var value = new WithDictionaryOfSpelledOutNullableDecimalKeys(new Dictionary<Nullable<decimal>, string> { [1.5m] = "a" });
        var jsonObject = JsonNode.Parse(BonSerializer.BonToJson(Serialize(value).Bytes))!.AsObject();
        jsonObject["body"]![0]![0]![0] = null; // The key of the only entry.
        var bytes = BonSerializer.JsonToBon(jsonObject.ToJsonString());

        Assert.Throws<DeserializationFailedException>(
            () => BonSerializer.Deserialize<WithDictionaryOfSpelledOutNullableDecimalKeys>(bytes));
    }

    [Fact]
    public void DictionaryOfSpelledOutNullableDecimalKeysRoundTrip() =>
        RoundTripSlow(new Dictionary<Nullable<decimal>, string> { [1.5m] = "a" });
#pragma warning restore CS8714

    [Fact]
    public void JsonOfDictionaryIsArrayOfPairs()
    {
        var json = BonSerializer.BonToJson(Serialize(new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }).Bytes);

        Assert.Equal("[[\"a\",1],[\"b\",2]]", JsonNode.Parse(json)!["body"]!.ToJsonString());
        Assert.Equal(2, BonSerializer.Deserialize<Dictionary<string, int>>(BonSerializer.JsonToBon(json))!.Count);
    }

    [Fact]
    public void JsonOfNullableDictionary()
    {
        var json = BonSerializer.BonToJson(Serialize(RealDefaultDictionary).Bytes);

        Assert.Null(JsonNode.Parse(json)!["body"]);
        Assert.Null(BonSerializer.Deserialize<Dictionary<int, Dog>>(BonSerializer.JsonToBon(json)));
    }
}

// A nullable key type is flagged by the compiler (CS8714) because a dictionary can't contain a null key, but nothing stops bytes
// containing one from reaching the deserializer.
#pragma warning disable CS8714
[BonObject]
public sealed record class WithDictionaryOfNullableGuidKeys([property: BonMember(1)] Dictionary<Guid?, string> Dictionary);

[BonObject]
public sealed record class WithDictionaryOfNullableDecimalKeys([property: BonMember(1)] Dictionary<decimal?, string> Dictionary);

// Spelled out on purpose: the source generator must treat Nullable<decimal> the same as decimal?.
[BonObject]
public sealed record class WithDictionaryOfSpelledOutNullableDecimalKeys(
    [property: BonMember(1)] Dictionary<Nullable<decimal>, string> Dictionary);
#pragma warning restore CS8714

[BonObject]
public sealed class WithArrayOfIntDogTuples((int, Dog)[] values) : WithArrayBase<(int, Dog)>(values, values)
{
    [BonMember(1)]
    public (int, Dog)[] Values => _values!;
}
