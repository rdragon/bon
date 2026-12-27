namespace Bon.Serializer.Test.BonObjects;

[BonObject]
[BonDerivedType(1, typeof(Leaf))]
[BonDerivedType(2, typeof(Node))]
public interface INode { }

[BonObject]
public sealed record class Node(
    [property: BonMember(1)] INode Left,
    [property: BonMember(2)] INode Right
) : INode;

[BonObject]
public sealed record class Leaf([property: BonMember(1)] int Int) : INode;
