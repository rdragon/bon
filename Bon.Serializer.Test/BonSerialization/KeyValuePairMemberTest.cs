namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests members of type KeyValuePair, which are handled by generated code.
/// See <see cref="ReflectionWriterTest"/> for a KeyValuePair that is serialized on its own.
/// </summary>
public sealed class KeyValuePairMemberTest : BonSerializerTestBase
{
    private static WithKeyValuePair WithKeyValuePair => new(KeyValuePair.Create(Dog, Int));
    private static WithNullableKeyValuePair WithNullableKeyValuePair => new(KeyValuePair.Create(Dog, Int));
    private static WithNullableKeyValuePair WithNull => new((KeyValuePair<Dog, int>?)null);
    private static WithAlternativeKeyValuePair WithAlternativeKeyValuePair => new(KeyValuePair.Create(Cat, Int.ToString()));

    [Fact] public void RoundTrip() => RoundTripFast(WithKeyValuePair);
    [Fact] public void NullableRoundTrip() => RoundTripFast(WithNullableKeyValuePair);
    [Fact] public void NullRoundTrip() => RoundTripFast(WithNull);

    [Fact] public void SerializesLikeTuple() => RequireSameSerialization(WithKeyValuePair, WithTuple2);
    [Fact] public void NullableSerializesLikeNullableTuple() => RequireSameSerialization(WithNullableKeyValuePair, WithNullableTuple2);
    [Fact] public void NullSerializesLikeNullTuple() => RequireSameSerialization(WithNull, DefaultWithNullableTuple2);

    [Fact] public void ToNullable() => DeserializeSlow(WithKeyValuePair, WithNullableKeyValuePair);
    [Fact] public void FromNullable() => DeserializeSlow(WithNullableKeyValuePair, WithKeyValuePair);
    [Fact] public void ItemsAreConverted() => DeserializeSlow(WithKeyValuePair, WithAlternativeKeyValuePair);
    [Fact] public void TupleToKeyValuePair() => DeserializeSlow(WithTuple2, WithAlternativeKeyValuePair);
    [Fact] public void KeyValuePairToTuple() => DeserializeSlow(WithKeyValuePair, WithAlternativeTuple2);

    [Fact]
    public void NestedRoundTrip()
    {
        var value = new WithNestedKeyValuePair(new(new(3, true), ["a", null]));

        var result = Serialize(value).DeserializeFast<WithNestedKeyValuePair>()!;

        Assert.Equal(value.Pair.Key, result.Pair.Key);
        Assert.Equal(value.Pair.Value, result.Pair.Value);
    }

    [Fact]
    public void ListRoundTrip()
    {
        var value = new WithKeyValuePairs { Pairs = [new(1, Dog), new(1, Dog), new(2, Dog)] };

        Assert.Equal(value.Pairs, Serialize(value).DeserializeFast<WithKeyValuePairs>()!.Pairs);
    }

    [Fact]
    public void DictionaryToList()
    {
        var result = Serialize(new WithDictionary(new() { [1] = Dog })).DeserializeFast<WithKeyValuePairs>()!;

        Assert.Equal([new(1, Dog)], result.Pairs);
    }

    [Fact]
    public void ListToDictionary()
    {
        var result = Serialize(new WithKeyValuePairs { Pairs = [new(1, Dog)] }).DeserializeFast<WithDictionary>()!;

        Assert.Equal(new Dictionary<int, Dog> { [1] = Dog }, result.Dictionary);
    }
}
