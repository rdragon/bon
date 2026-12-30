namespace Bon.Serializer.Test.BonObjects;

[BonObject] public readonly record struct EmptyStruct;
[BonObject] public readonly record struct House([property: BonMember(1)] int Floors);
[BonObject] public readonly record struct HoldsHouse([property: BonMember(1)] House House);
[BonObject] public readonly record struct HoldsNullableHouse([property: BonMember(1)] House? House);
[BonObject] public readonly record struct HoldsInt([property: BonMember(1)] int Int);

// The number is the length of the chain of structs that each only contain the next one.
[BonObject] public readonly record struct Chain1([property: BonMember(1)] int Value);
[BonObject] public readonly record struct Chain2([property: BonMember(1)] Chain1 Next);
[BonObject] public readonly record struct Chain3([property: BonMember(1)] Chain2 Next);
[BonObject] public readonly record struct Chain4([property: BonMember(1)] Chain3 Next);
[BonObject] public readonly record struct Chain5([property: BonMember(1)] Chain4 Next);
[BonObject] public readonly record struct Chain6([property: BonMember(1)] Chain5 Next);
[BonObject] public readonly record struct Chain7([property: BonMember(1)] Chain6 Next);
[BonObject] public readonly record struct Chain8([property: BonMember(1)] Chain7 Next);
[BonObject] public readonly record struct Chain9([property: BonMember(1)] Chain8 Next);
[BonObject] public readonly record struct Chain10([property: BonMember(1)] Chain9 Next) : IChain10;
[BonObject] public readonly record struct Chain11([property: BonMember(1)] Chain10 Next);

// These take up a byte themselves, so they do not belong to the chain.
[BonObject] public sealed record class HoldsChain10([property: BonMember(1)] Chain10 Chain) : IHoldsChain10;
[BonObject, BonDerivedType(1, typeof(Chain10))] public interface IChain10;

// The class belongs to the chain if it is written as this interface.
[BonObject, BonDerivedType(1, typeof(HoldsChain10))] public interface IHoldsChain10;

[BonObject] public sealed record class HoldsChain11([property: BonMember(1)] Chain11 Chain);

/// <summary>
/// Has all types that always take up the same number of bytes, and a few other types in between.
/// </summary>
[BonObject]
public readonly record struct WithFixedWidths(
    [property: BonMember(1)] bool Bool,
    [property: BonMember(2)] byte Byte,
    [property: BonMember(3)] sbyte SByte,
    [property: BonMember(4)] short Short,
    [property: BonMember(5)] ushort UShort,
    [property: BonMember(6)] int Int,
    [property: BonMember(7)] uint UInt,
    [property: BonMember(8)] string? String,
    [property: BonMember(9)] long Long,
    [property: BonMember(10)] int? NullableInt,
    [property: BonMember(11)] ulong ULong,
    [property: BonMember(12)] float Float,
    [property: BonMember(13)] double Double,
    [property: BonMember(14)] SmallEnum Enum,
    [property: BonMember(15)] DateTime DateTime,
    [property: BonMember(16)] DateTimeOffset DateTimeOffset,
    [property: BonMember(17)] TimeSpan TimeSpan,
    [property: BonMember(18)] TimeOnly TimeOnly,
    [property: BonMember(19)] (int, long) Tuple);

public enum SmallEnum : byte { A, B, C }

[BonObject]
public sealed class WithFixedWidthCollections
{
    [BonMember(1)] public WithFixedWidths[]? Array { get; set; }
    [BonMember(2)] public List<WithFixedWidths>? List { get; set; }
    [BonMember(3)] public HashSet<WithFixedWidths>? Set { get; set; }
    [BonMember(4)] public IReadOnlyList<WithFixedWidths>? ReadOnlyList { get; set; }
    [BonMember(5)] public WithFixedWidths?[]? Nullables { get; set; }
}

/// <summary>
/// The members take up more bytes than can be taken from the reader at once.
/// </summary>
[BonObject]
public record struct WithManyLongs
{
    [BonMember(1)] public long X1 { get; set; }
    [BonMember(2)] public long X2 { get; set; }
    [BonMember(3)] public long X3 { get; set; }
    [BonMember(4)] public long X4 { get; set; }
    [BonMember(5)] public long X5 { get; set; }
    [BonMember(6)] public long X6 { get; set; }
    [BonMember(7)] public long X7 { get; set; }
    [BonMember(8)] public long X8 { get; set; }
    [BonMember(9)] public long X9 { get; set; }
    [BonMember(10)] public long X10 { get; set; }
    [BonMember(11)] public long X11 { get; set; }
    [BonMember(12)] public long X12 { get; set; }
    [BonMember(13)] public long X13 { get; set; }
    [BonMember(14)] public long X14 { get; set; }
    [BonMember(15)] public long X15 { get; set; }
    [BonMember(16)] public long X16 { get; set; }
    [BonMember(17)] public long X17 { get; set; }
    [BonMember(18)] public long X18 { get; set; }
    [BonMember(19)] public long X19 { get; set; }
    [BonMember(20)] public long X20 { get; set; }
    [BonMember(21)] public long X21 { get; set; }
    [BonMember(22)] public long X22 { get; set; }
    [BonMember(23)] public long X23 { get; set; }
    [BonMember(24)] public long X24 { get; set; }
    [BonMember(25)] public long X25 { get; set; }
    [BonMember(26)] public long X26 { get; set; }
    [BonMember(27)] public long X27 { get; set; }
    [BonMember(28)] public long X28 { get; set; }
    [BonMember(29)] public long X29 { get; set; }
    [BonMember(30)] public long X30 { get; set; }
    [BonMember(31)] public long X31 { get; set; }
    [BonMember(32)] public long X32 { get; set; }
    [BonMember(33)] public long X33 { get; set; }
    [BonMember(34)] public long X34 { get; set; }
    [BonMember(35)] public long X35 { get; set; }
    [BonMember(36)] public long X36 { get; set; }
    [BonMember(37)] public long X37 { get; set; }
    [BonMember(38)] public long X38 { get; set; }
    [BonMember(39)] public long X39 { get; set; }
    [BonMember(40)] public long X40 { get; set; }
}
