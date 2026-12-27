namespace Bon.Benchmarks.Deserialization.Benchmarks;

/// <summary>
/// Reads data whose schema differs from the schema of the target type.
/// </summary>
[MemoryDiagnoser]
public class DeserializeArrayWithOtherSchema
{
    private const int N = 100_000;

    private readonly MemoryStream _stream = new();
    private BonSerializer _bonSerializer = null!;

    [GlobalSetup]
    public async Task Setup()
    {
        _bonSerializer = await BonSerializer.CreateAsync(new BonSerializerContext(), new InMemoryLayoutFile());
        _bonSerializer.Serialize(_stream, Enumerable.Range(0, N).Select(i => new OldItem { A = i, B = i }).ToArray());
    }

    [Benchmark]
    public SameItem[] AllMembersPresent() => Deserialize<SameItem[]>();

    [Benchmark]
    public InitSameItem[] AllMembersPresentWithInit() => Deserialize<InitSameItem[]>();

    [Benchmark]
    public ItemWithNewMember[] MissingMember() => Deserialize<ItemWithNewMember[]>();

    [Benchmark]
    public InitItemWithNewMember[] MissingMemberWithInit() => Deserialize<InitItemWithNewMember[]>();

    private T Deserialize<T>()
    {
        _stream.Position = 0;
        return _bonSerializer.Deserialize<T>(_stream)!;
    }
}

[BonObject]
public sealed class OldItem
{
    [BonMember(1)] public int A { get; set; }
    [BonMember(2)] public int B { get; set; }
}

// The member type differs from that of OldItem, so that these are read with another schema.
[BonObject]
public sealed class SameItem
{
    [BonMember(1)] public long A { get; set; }
    [BonMember(2)] public long B { get; set; }
}

[BonObject]
public sealed class InitSameItem
{
    [BonMember(1)] public long A { get; init; }
    [BonMember(2)] public long B { get; init; }
}

[BonObject]
public sealed class ItemWithNewMember
{
    [BonMember(1)] public int A { get; set; }
    [BonMember(2)] public int B { get; set; }
    [BonMember(3)] public int C { get; set; } = 3;
}

[BonObject]
public sealed class InitItemWithNewMember
{
    [BonMember(1)] public int A { get; init; }
    [BonMember(2)] public int B { get; init; }
    [BonMember(3)] public int C { get; init; } = 3;
}
