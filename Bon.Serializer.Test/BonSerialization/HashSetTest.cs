using System.Collections;

namespace Bon.Serializer.Test.BonSerialization;

public sealed class HashSetTest : BonSerializerTestBase
{
    // A set is serialized in the same way as any other collection.
    // The types without a generated reader and writer (here: sets of Guid) test the runtime code. WithSets tests the generated code.

    private static readonly Guid GuidA = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid GuidB = new("22222222-2222-2222-2222-222222222222");

    private static WithSets CreateWithSets() => new()
    {
        HashSet = ["a", null],
        ISet = new HashSet<int> { 1, 2 },
        IReadOnlySet = new HashSet<byte> { 3, 4 },
    };

    [Fact] public void HashSetSerializesLikeArray() => RequireSameSerialization(new[] { GuidA, GuidB }, new HashSet<Guid> { GuidA, GuidB });
    [Fact] public void ISetSerializesLikeArray() => RequireSameSerialization<Guid[], ISet<Guid>>([GuidA, GuidB], new HashSet<Guid> { GuidA, GuidB });
    [Fact] public void IReadOnlySetSerializesLikeArray() => RequireSameSerialization<Guid[], IReadOnlySet<Guid>>([GuidA, GuidB], new HashSet<Guid> { GuidA, GuidB });

    [Fact]
    public void WithSetsSerializesLikeWithArrays() =>
        RequireSameSerialization(
            new WithSetsAsArrays { HashSet = ["a", null], ISet = [1, 2], IReadOnlySet = [3, 4] },
            CreateWithSets());

    [Fact] public void ArrayToHashSet() => AssertSet(Read<Guid[], HashSet<Guid>>([GuidA, GuidB]), GuidA, GuidB);
    [Fact] public void ArrayToISet() => AssertSet(Read<Guid[], ISet<Guid>>([GuidA, GuidB]), GuidA, GuidB);
    [Fact] public void ArrayToIReadOnlySet() => AssertSet(Read<Guid[], IReadOnlySet<Guid>>([GuidA, GuidB]), GuidA, GuidB);
    [Fact] public void HashSetToHashSet() => AssertSet(Read<HashSet<Guid>, HashSet<Guid>>([GuidA, GuidB]), GuidA, GuidB);
    [Fact] public void HashSetToList() => Assert.Equal([GuidA, GuidB], Read<HashSet<Guid>, List<Guid>>([GuidA, GuidB])!);
    [Fact] public void EmptyHashSet() => AssertSet(Read<HashSet<Guid>, HashSet<Guid>>([]));
    [Fact] public void NullHashSet() => Assert.Null(Read<HashSet<Guid>?, HashSet<Guid>>(null));

    [Fact] public void DuplicatesAreRemoved() => AssertSet(Read<Guid[], HashSet<Guid>>([GuidA, GuidB, GuidA]), GuidA, GuidB);

    [Fact]
    public void ElementsThatBecomeTheSameAreRemoved() =>
        AssertSet(Read<int[], HashSet<byte>>([300, 400, 1]), (byte)255, (byte)1);

    [Fact]
    public void GeneratedRoundTrip()
    {
        var result = Read<WithSets, WithSets>(CreateWithSets())!;

        AssertSet(result.HashSet, "a", null);
        AssertSet(result.ISet, 1, 2);
        AssertSet(result.IReadOnlySet, (byte)3, (byte)4);
    }

    [Fact]
    public void GeneratedRoundTripOfNull()
    {
        var result = Read<WithSets, WithSets>(new WithSets())!;

        Assert.Null(result.HashSet);
        Assert.Null(result.ISet);
        Assert.Null(result.IReadOnlySet);
    }

    [Fact]
    public void GeneratedReaderRemovesDuplicates()
    {
        var result = Read<WithSetsAsArrays, WithSets>(new() { HashSet = ["a", "a"], ISet = [1, 1], IReadOnlySet = [3, 3] })!;

        AssertSet(result.HashSet, "a");
        AssertSet(result.ISet, 1);
        AssertSet(result.IReadOnlySet, (byte)3);
    }

    // A set that only implements IReadOnlySet<T>, so it is not an ICollection<T>.

    [Fact]
    public void SetThatChangesItsCountIsRejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Serialize<IReadOnlySet<Guid>>(new MisreportingSet<Guid>([GuidA])));
        Assert.Equal("Set was modified.", exception.Message);
    }

    [Fact]
    public void GeneratedWriterRejectsSetThatChangesItsCount()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Serialize(new WithSets { IReadOnlySet = new MisreportingSet<byte>([1]) }));
        Assert.Equal("Set was modified.", exception.Message);
    }

    private TTarget? Read<TSource, TTarget>(TSource value) => BonSerializer.Deserialize<TTarget>(Serialize(value).Bytes);

    private static void AssertSet<T>(IEnumerable<T>? actual, params T[] expected)
    {
        var set = Assert.IsType<HashSet<T>>(actual);
        Assert.Equal(expected.Length, set.Count);
        Assert.True(set.SetEquals(expected));
    }
}

/// <summary>
/// Reports one element more than it enumerates.
/// </summary>
internal sealed class MisreportingSet<T>(HashSet<T> set) : IReadOnlySet<T>
{
    public int Count => set.Count + 1;
    public IEnumerator<T> GetEnumerator() => set.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public bool Contains(T item) => set.Contains(item);
    public bool IsProperSubsetOf(IEnumerable<T> other) => set.IsProperSubsetOf(other);
    public bool IsProperSupersetOf(IEnumerable<T> other) => set.IsProperSupersetOf(other);
    public bool IsSubsetOf(IEnumerable<T> other) => set.IsSubsetOf(other);
    public bool IsSupersetOf(IEnumerable<T> other) => set.IsSupersetOf(other);
    public bool Overlaps(IEnumerable<T> other) => set.Overlaps(other);
    public bool SetEquals(IEnumerable<T> other) => set.SetEquals(other);
}

[BonObject]
public sealed class WithSets
{
    [BonMember(1)] public HashSet<string?>? HashSet { get; set; }
    [BonMember(2)] public ISet<int>? ISet { get; set; }
    [BonMember(3)] public IReadOnlySet<byte>? IReadOnlySet { get; set; }
}

[BonObject]
public sealed class WithSetsAsArrays
{
    [BonMember(1)] public string?[]? HashSet { get; set; }
    [BonMember(2)] public int[]? ISet { get; set; }
    [BonMember(3)] public byte[]? IReadOnlySet { get; set; }
}
