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

    [Fact]
    public void RecursiveBaseMembers()
    {
        var part = new IntPart
        {
            Value = 1,
            Parent = new StringPart { Value = "a", Parent = new EmptyPart { Parent = new IntPart { Value = 2 } } },
            Children = [new EmptyPart(), new StringPart { Value = "b", Children = [new IntPart { Value = 3 }] }],
        };

        RequirePart(Serialize(part).DeserializeFast<IntPart>());
        RequirePart(Serialize<Part>(part).DeserializeFast<Part>());

        static void RequirePart(Part? value)
        {
            var part = Assert.IsType<IntPart>(value);
            var parent = Assert.IsType<StringPart>(part.Parent);
            var grandparent = Assert.IsType<EmptyPart>(parent.Parent);
            Assert.Equal(1, part.Value);
            Assert.Equal("a", parent.Value);
            Assert.Equal(2, Assert.IsType<IntPart>(grandparent.Parent).Value);

            Assert.Equal(2, part.Children!.Count);
            Assert.IsType<EmptyPart>(part.Children[0]);
            var child = Assert.IsType<StringPart>(part.Children[1]);
            Assert.Equal("b", child.Value);
            Assert.Equal(3, Assert.IsType<IntPart>(Assert.Single(child.Children!)).Value);
        }
    }

    [Fact]
    public void ImplementationsThatDeriveFromEachOther()
    {
        var tool = Assert.IsType<Tool>(RoundTrip(new Tool { Weight = 1 }));
        Assert.Equal(1, tool.Weight);

        var drill = Assert.IsType<Drill>(RoundTrip(new Drill { Weight = 2, Speed = 3 }));
        Assert.Equal((2, 3), (drill.Weight, drill.Speed));

        var cordlessDrill = Assert.IsType<CordlessDrill>(RoundTrip(new CordlessDrill { Weight = 4, Speed = 5, Battery = 6 }));
        Assert.Equal((4, 5, 6), (cordlessDrill.Weight, cordlessDrill.Speed, cordlessDrill.Battery));

        ITool? RoundTrip(ITool value) => Serialize(value).DeserializeFast<ITool>();
    }

    [Fact]
    public void UnregisteredClassIsNotWrittenAsItsBaseClass()
    {
        RequireFailure<ITool>(new HammerDrill());
        RequireFailure<ITool[]>([new Drill(), new HammerDrill()]);

        void RequireFailure<T>(T value)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.Serialize(value));

            Assert.Contains(nameof(HammerDrill), exception.Message);
            Assert.Contains("has not been registered via the [BonDerivedType] attribute", exception.Message);
        }
    }

    [Fact]
    public void DerivedClassIsNotWrittenAsItsNonAbstractBaseClass()
    {
        RequireFailure<Tool>(new Drill());
        RequireFailure<Tool[]>([new Tool(), new Drill()]);
        RequireFailure<(int, Tool)>((1, new Drill()));
        RequireFailure(new WithTool { Tool = new Drill() });

        void RequireFailure<T>(T value)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.Serialize(value));

            Assert.Contains($"Cannot serialize '{typeof(Drill)}' as '{typeof(Tool)}'", exception.Message);
        }
    }

    [Fact]
    public void NonAbstractBaseClassIsWrittenAsItself()
    {
        var tool = Serialize(new WithTool { Tool = new Tool { Weight = 1 } }).DeserializeFast<WithTool>()?.Tool;

        Assert.Equal(1, Assert.IsType<Tool>(tool).Weight);
    }

    private static void RequireVehicle(VehicleBase? value)
    {
        var vehicle = Assert.IsType<Vehicle>(value);
        Assert.Equal(4, vehicle.Wheels);
        Assert.Equal(5, vehicle.Id);
        Assert.Equal("a", vehicle.Name);
    }
}
