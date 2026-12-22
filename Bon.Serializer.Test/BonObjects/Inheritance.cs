namespace Bon.Serializer.Test.BonObjects;

// The base class of these types intentionally has no BonObject attribute.
public abstract class EntityBase
{
    [BonMember(2)] public int Id { get; set; }
}

[BonObject]
[BonInclude(1, typeof(Vehicle))]
public abstract class VehicleBase : EntityBase
{
    [BonMember(3)] public string? Name { get; set; }
}

[BonObject]
public sealed class Vehicle : VehicleBase
{
    [BonMember(1)] public int Wheels { get; set; }
}

/// <summary>
/// Has the same structure as <see cref="Vehicle"/>, but without inheritance.
/// </summary>
[BonObject]
public sealed class FlatVehicle
{
    [BonMember(1)] public int Wheels { get; set; }
    [BonMember(2)] public int Id { get; set; }
    [BonMember(3)] public string? Name { get; set; }
}

public abstract record class ShapeBase([property: BonMember(1)] string Color);

[BonObject]
public sealed record class Circle(string Color, [property: BonMember(2)] int Radius) : ShapeBase(Color);

[BonObject]
[BonInclude(1, typeof(IntPart))]
[BonInclude(2, typeof(StringPart))]
[BonInclude(3, typeof(EmptyPart))]
public abstract class Part
{
    [BonMember(1)] public Part? Parent { get; set; }
    [BonMember(2)] public List<Part>? Children { get; set; }
}

[BonObject]
public sealed class IntPart : Part
{
    [BonMember(3)] public int Value { get; set; }
}

[BonObject]
public sealed class StringPart : Part
{
    [BonMember(4)] public string? Value { get; set; }
}

[BonObject]
public sealed class EmptyPart : Part;
