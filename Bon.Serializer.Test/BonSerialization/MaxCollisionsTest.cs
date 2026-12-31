namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests the option <see cref="BonSerializerOptions.MaxCollisions"/>, which limits how many elements can end up in the same bucket of a set or dictionary.
/// </summary>
public sealed class MaxCollisionsTest
{
    private const int Max = 10;

    private readonly BonSerializer _unlimited = BonSerializer.Create(new TestBonSerializerContext());
    private readonly BonSerializer _limited = BonSerializer.Create(new TestBonSerializerContext(), new() { MaxCollisions = Max });

    // The members have a generated reader. A set or dictionary that is read from another collection type uses the runtime code.

    [Fact] public void GeneratedSet() => Check(count => new WithCollidingKeys { Set = [.. Longs(count)] }, value => value.Set!.Count);
    [Fact] public void GeneratedDictionary() => Check(count => new WithCollidingKeys { Dictionary = Longs(count).ToDictionary(x => x, _ => 1) }, value => value.Dictionary!.Count);
    [Fact] public void RuntimeSet() => Check<long[], HashSet<long>>(Longs, set => set.Count);
    [Fact] public void RuntimeISet() => Check<long[], ISet<long>>(Longs, set => set.Count);
    [Fact] public void RuntimeDictionary() => Check<(long, int)[], Dictionary<long, int>>(count => [.. Longs(count).Select(x => (x, 1))], dictionary => dictionary.Count);

    [Fact] public void Tuples() => Check<(long, int)[], HashSet<(long, int)>>(count => [.. Longs(count).Select(x => (x, 1))], set => set.Count);
    [Fact] public void OwnStructs() => Check<CollidingKey[], HashSet<CollidingKey>>(count => [.. Longs(count).Select(x => new CollidingKey(x))], set => set.Count);

    // The hash codes are different, but the buckets are the same.
    [Fact]
    public void DifferentHashCodesInTheSameBucket() =>
        Check<int[], HashSet<int>>(count => [.. Enumerable.Range(1, count).Select(i => i * new HashSet<int>(count).Capacity)], set => set.Count);

    // Null has the hash code 0, like the other elements.
    [Fact]
    public void NullCounts() =>
        Check<long?[], HashSet<long?>>(count => [null, .. Longs(count - 1).Select(x => (long?)x)], set => set.Count);

    [Fact]
    public void EqualElementsDoNotCount()
    {
        var bytes = _unlimited.Serialize(Longs(Max).Concat(Longs(Max)).Concat(Enumerable.Repeat(0L, 100)).ToArray());

        Assert.Equal(Max, _limited.Deserialize<HashSet<long>>(bytes)!.Count);
    }

    [Fact]
    public void EqualKeysDoNotCount()
    {
        var bytes = _unlimited.Serialize(Enumerable.Range(0, 100).Select(i => (5L, i)).ToArray());

        Assert.Equal(new Dictionary<long, int> { [5] = 99 }, _limited.Deserialize<Dictionary<long, int>>(bytes));
    }

    [Fact]
    public void NullKeyFails()
    {
        var bytes = _unlimited.Serialize(Enumerable.Range(0, 100).Select(i => (i == 50 ? null : $"{i}", i)).ToArray());

        var exception = Assert.Throws<DeserializationFailedException>(() => _limited.Deserialize<Dictionary<string, int>>(bytes));
        Assert.Equal("A dictionary key is null.", exception.Message);
    }

    [Fact]
    public void ElementsInDifferentBucketsAreAccepted()
    {
        var numbers = Enumerable.Range(0, 10_000).ToArray();

        Assert.True(_limited.Deserialize<HashSet<int>>(_unlimited.Serialize(numbers))!.SetEquals(numbers));
    }

    [Fact]
    public async Task SerializerWithLayoutFileHasTheSameOption()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new InMemoryLayoutFile(), new() { MaxCollisions = Max });
        var bytes = serializer.Serialize(Longs(Max + 1));

        Assert.Throws<DeserializationFailedException>(() => serializer.Deserialize<HashSet<long>>(bytes));
        Assert.Throws<DeserializationFailedException>(() => serializer.Deserialize<HashSet<long>>(bytes.AsMemory()));
        Assert.Throws<DeserializationFailedException>(() => serializer.Deserialize<HashSet<long>>(new MemoryStream(bytes)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void LimitMustBePositive(int maxCollisions)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new BonSerializerOptions { MaxCollisions = maxCollisions });

        Assert.Equal("MaxCollisions", exception.ParamName);
    }

    private void Check<T>(Func<int, T> createValue, Func<T, int> getCount) => Check<T, T>(createValue, getCount);

    /// <summary>
    /// Checks that the limit itself is accepted and that one more is not.
    /// </summary>
    private void Check<TSource, TTarget>(Func<int, TSource> createValue, Func<TTarget, int> getCount)
    {
        var allowed = _unlimited.Serialize(createValue(Max));
        var tooMany = _unlimited.Serialize(createValue(Max + 1));

        Assert.Equal(Max, getCount(_limited.Deserialize<TTarget>(allowed)!));

        var exception = Assert.Throws<DeserializationFailedException>(() => _limited.Deserialize<TTarget>(tooMany));
        Assert.Equal("More than 10 elements of a set or keys of a dictionary have colliding hash codes.", exception.Message);

        // This also checks that the limit does not stay behind in a reader that is used by both serializers.
        Assert.Equal(Max, getCount(_limited.Deserialize<TTarget>(allowed)!));
        Assert.Equal(Max + 1, getCount(_unlimited.Deserialize<TTarget>(tooMany)!));
    }

    /// <summary>
    /// Returns different numbers that all have the hash code 0.
    /// </summary>
    private static long[] Longs(int count) => [.. Enumerable.Range(0, count).Select(i => ((long)i << 32) | (uint)i)];
}

[BonObject]
public readonly record struct CollidingKey([property: BonMember(1)] long Value);

[BonObject]
public sealed class WithCollidingKeys
{
    [BonMember(1)] public HashSet<long>? Set { get; set; }
    [BonMember(2)] public Dictionary<long, int>? Dictionary { get; set; }
}
