namespace Bon.Serializer.Test.BonObjects;

/// <summary>
/// Two types that refer to each other and have the same structure.
/// They share one layout, which refers to itself.
/// </summary>
[BonObject]
public sealed class MutualA
{
    [BonMember(1)] public MutualB? B { get; set; }
}

[BonObject]
public sealed class MutualB
{
    [BonMember(1)] public MutualA? A { get; set; }
}
