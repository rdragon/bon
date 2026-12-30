namespace Bon.Serializer.Test.BonObjects;

/// <summary>
/// An interface that is implemented by structs.
/// </summary>
[BonObject]
[BonDerivedType(1, typeof(Square))]
[BonDerivedType(2, typeof(Disc))]
public interface IShape;

[BonObject] public readonly record struct Square([property: BonMember(1)] int Size) : IShape;
[BonObject] public sealed record Disc([property: BonMember(1)] int Radius) : IShape;

/// <summary>
/// A later version of <see cref="IShape"/>. The members of the implementations have another type.
/// </summary>
[BonObject]
[BonDerivedType(1, typeof(SquareV2))]
[BonDerivedType(2, typeof(DiscV2))]
public interface IShapeV2;

[BonObject] public readonly record struct SquareV2([property: BonMember(1)] long Size) : IShapeV2;
[BonObject] public sealed record DiscV2([property: BonMember(1)] long Radius) : IShapeV2;

[BonObject] public sealed record WithNullableBoolAndInt([property: BonMember(1)] bool? Value, [property: BonMember(2)] int Next);
[BonObject] public sealed record WithNullableUIntAndInt([property: BonMember(1)] uint? Value, [property: BonMember(2)] int Next);


[BonObject] public sealed record WithJaggedArray([property: BonMember(1)] int[][] Values);
[BonObject] public sealed record WithJaggedByteArray([property: BonMember(1)] byte[]?[]?[] Values);

[BonObject]
public sealed class WithKeywordMembers
{
#pragma warning disable IDE1006 // Members named after keywords are what is tested.
    [BonMember(1)] public int @class { get; set; }
    [BonMember(2)] public string? @event { get; set; }
#pragma warning restore IDE1006
}

public static class Outer
{
    [BonObject] public sealed record Inner<T>([property: BonMember(1)] T Value);
}

[BonObject] public sealed record WithNestedGenericClass([property: BonMember(1)] Outer.Inner<int> Value);
