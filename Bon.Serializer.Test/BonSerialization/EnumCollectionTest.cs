namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// The enum values in a collection are read and written all at once, like numbers.
/// </summary>
public sealed class EnumCollectionTest : BonSerializerTestBase
{
    private static readonly IntEnum[] IntEnums = [IntEnum.A, IntEnum.B, (IntEnum)(-1), (IntEnum)int.MaxValue];
    private static readonly ByteEnum[] ByteEnums = [ByteEnum.A, ByteEnum.B, (ByteEnum)255];
    private static readonly LongEnum[] LongEnums = [LongEnum.Min, LongEnum.Zero, LongEnum.Max];

    // These use the runtime writers and readers.

    [Fact] public void ArrayOfInts() => Assert.Equal(IntEnums, RoundTripNow(IntEnums));
    [Fact] public void ArrayOfBytes() => Assert.Equal(ByteEnums, RoundTripNow(ByteEnums));
    [Fact] public void ArrayOfLongs() => Assert.Equal(LongEnums, RoundTripNow(LongEnums));
    [Fact] public void ListOfLongs() => Assert.Equal(LongEnums, RoundTripNow(LongEnums.ToList()));
    [Fact] public void SetOfLongs() => Assert.Equal(LongEnums, RoundTripNow(LongEnums.ToHashSet()));
    [Fact] public void Lazy() => Assert.Equal(LongEnums, RoundTripNow(LongEnums.Select(x => x)));
    [Fact] public void Nullable() => Assert.Equal([LongEnum.Max, null], RoundTripNow(new LongEnum?[] { LongEnum.Max, null })!);
    [Fact] public void Empty() => Assert.Empty(RoundTripNow(System.Array.Empty<LongEnum>())!);
    [Fact] public void Null() => Assert.Null(RoundTripNow<LongEnum[]?>(null));

    [Fact]
    public void SameBytesAsNumbers()
    {
        Assert.Equal(BonSerializer.Serialize(LongEnums.Select(x => (long)x).ToArray()), BonSerializer.Serialize(LongEnums));
        Assert.Equal(BonSerializer.Serialize(ByteEnums.Select(x => (byte)x).ToArray()), BonSerializer.Serialize(ByteEnums));
    }

    [Fact]
    public void ReadFromOtherTypes()
    {
        Assert.Equal([ByteEnum.A, ByteEnum.B], BonSerializer.Deserialize<ByteEnum[]>(BonSerializer.Serialize(new[] { 169L, 155L }))!);
        Assert.Equal([ByteEnum.A, ByteEnum.B], BonSerializer.Deserialize<List<ByteEnum>>(BonSerializer.Serialize(new[] { "A", "155" }))!);
        Assert.Equal([169, 155], BonSerializer.Deserialize<int[]>(BonSerializer.Serialize(new[] { ByteEnum.A, ByteEnum.B }))!);
    }

    [Fact]
    public void CountIsTooLarge()
    {
        var message = BonSerializer.Serialize(LongEnums);

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<LongEnum[]>(message[..^1]));
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<List<LongEnum>>(message[..^1]));
    }

    // The members use the generated writers and readers.

    [Fact]
    public void Members()
    {
        var value = new WithEnumCollections
        {
            Array = LongEnums,
            List = [.. ByteEnums],
            Lazy = IntEnums.Select(x => x),
            Set = [.. LongEnums],
            WithoutAttribute = [DayOfWeek.Friday, DayOfWeek.Monday],
        };

        var result = RoundTripNow(value)!;

        Assert.Equal(value.Array, result.Array);
        Assert.Equal(value.List, result.List);
        Assert.Equal(value.Lazy, result.Lazy);
        Assert.Equal(value.Set, result.Set);
        Assert.Equal(value.WithoutAttribute, result.WithoutAttribute);
        Assert.Equal(DayOfWeek.Friday, RoundTripNow(DayOfWeek.Friday));
    }

    [Fact]
    public void NullMembers()
    {
        var result = RoundTripNow(new WithEnumCollections())!;

        Assert.Null(result.Array);
        Assert.Null(result.List);
        Assert.Null(result.Lazy);
    }

    private T? RoundTripNow<T>(T value) => BonSerializer.Deserialize<T>(BonSerializer.Serialize(value));
}

[BonObject]
public enum LongEnum : long { Min = long.MinValue, Zero = 0, Max = long.MaxValue }

[BonObject]
public sealed class WithEnumCollections
{
    [BonMember(1)] public LongEnum[]? Array { get; set; }
    [BonMember(2)] public List<ByteEnum>? List { get; set; }
    [BonMember(3)] public IEnumerable<IntEnum>? Lazy { get; set; }
    [BonMember(4)] public HashSet<LongEnum>? Set { get; set; }
    [BonMember(5)] public List<DayOfWeek>? WithoutAttribute { get; set; }
}
