namespace Bon.Serializer.Test.BonObjects;

[BonObject] public sealed record WithJaggedArray([property: BonMember(1)] int[][] Values);
[BonObject] public sealed record WithJaggedByteArray([property: BonMember(1)] byte[]?[]?[] Values);

[BonObject]
public sealed class WithKeywordMembers
{
    [BonMember(1)] public int @class { get; set; }
    [BonMember(2)] public string? @event { get; set; }
}

public static class Outer
{
    [BonObject] public sealed record Inner<T>([property: BonMember(1)] T Value);
}

[BonObject] public sealed record WithNestedGenericClass([property: BonMember(1)] Outer.Inner<int> Value);
