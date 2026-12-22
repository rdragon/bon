namespace Bon.Serializer.Test.BonSerialization;

public sealed class InheritedMembersTest : BonSerializerTestBase
{
    private static Vehicle Vehicle => new() { Wheels = 4, Id = 5, Name = "a" };

    [Fact]
    public void RoundTrip() => RequireVehicle(Serialize(Vehicle).DeserializeFast<Vehicle>());

    [Fact]
    public void RoundTripAsAbstractClass() =>
        RequireVehicle(Serialize<VehicleBase>(Vehicle).DeserializeFast<VehicleBase>());

    [Fact]
    public void RoundTripUsingConstructor() =>
        Assert.Equal(new Circle("red", 3), Serialize(new Circle("red", 3)).DeserializeFast<Circle>());

    // Data that was written before the inherited members were serialized does not contain these members.
    [Fact]
    public void InheritedMembersMissingInData()
    {
        var result = Serialize(Dog).DeserializeSlow<Vehicle>()!;

        Assert.Equal(Age, result.Wheels);
        Assert.Equal(0, result.Id);
        Assert.Null(result.Name);
    }

    private static void RequireVehicle(VehicleBase? value)
    {
        var vehicle = Assert.IsType<Vehicle>(value);
        Assert.Equal(4, vehicle.Wheels);
        Assert.Equal(5, vehicle.Id);
        Assert.Equal("a", vehicle.Name);
    }
}
