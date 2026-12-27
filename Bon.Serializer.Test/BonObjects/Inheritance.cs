namespace Bon.Serializer.Test.BonObjects;

// The base class of these types intentionally has no BonObject attribute.
public abstract class EntityBase
{
    [BonMember(2)] public int Id { get; set; }
}

[BonObject]
[BonDerivedType(1, typeof(Vehicle))]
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
[BonDerivedType(1, typeof(IntPart))]
[BonDerivedType(2, typeof(StringPart))]
[BonDerivedType(3, typeof(EmptyPart))]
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

// The IDs are in a different order than the inheritance hierarchy.
[BonObject]
[BonDerivedType(1, typeof(Tool))]
[BonDerivedType(2, typeof(CordlessDrill))]
[BonDerivedType(3, typeof(Drill))]
public interface ITool;

[BonObject]
public class Tool : ITool
{
    [BonMember(1)] public int Weight { get; set; }
}

[BonObject]
public class Drill : Tool
{
    [BonMember(2)] public int Speed { get; set; }
}

[BonObject]
public sealed class CordlessDrill : Drill
{
    [BonMember(3)] public int Battery { get; set; }
}

[BonObject]
public sealed class WithTool
{
    [BonMember(1)] public Tool? Tool { get; set; }
}

// Intentionally not registered as an implementation of ITool.
[BonObject]
public sealed class HammerDrill : Drill
{
    [BonMember(3)] public int Impact { get; set; }
}
