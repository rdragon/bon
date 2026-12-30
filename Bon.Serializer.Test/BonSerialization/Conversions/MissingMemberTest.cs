namespace Bon.Serializer.Test.BonSerialization.Conversions;

public sealed class MissingMemberTest : BonSerializerTestBase
{
    // A member that is missing from the data is never set.

    private T Read<T>() => Serialize(new WithInt(7)).DeserializeSlow<T>()!;

    [Fact]
    public void PropertiesAndFieldsKeepTheirInitializers()
    {
        var result = Read<WithInitializers>();

        Assert.Equal(7, result.Int);
        Assert.Equal([], result.List);
        Assert.Equal("init", result.InitOnly);
        Assert.Equal(2, result.Field);
        Assert.Equal(3, result.SetByConstructor);
        Assert.Null(result.WithoutInitializer);
    }

    [Fact]
    public void EachInstanceGetsItsOwnValue()
    {
        var result = Serialize(new[] { new WithInt(1), new WithInt(2) }).DeserializeSlow<WithInitializers[]>()!;

        Assert.NotSame(result[0]!.List, result[1]!.List);
    }

    [Fact]
    public void StructsKeepTheirInitializers()
    {
        Assert.Equal(5, Read<StructWithInitializer>().Other);
        Assert.Equal(5, Read<StructWithInitializer?>()!.Value.Other);
    }

    [Fact]
    public void RequiredMembersKeepTheirValue()
    {
        var result = Read<WithRequiredMember>();

        Assert.Equal(7, result.Int);
        Assert.Null(result.Required);
        Assert.Equal("initializer", result.RequiredWithInitializer);
        Assert.Equal(5, result.Other);
    }

    [Fact]
    public void RequiredMembersInTheDataAreSet()
    {
        var result = Serialize(new RequiredSource { Int = 1, Required = "a", RequiredWithInitializer = "b" })
            .DeserializeSlow<WithRequiredMember>()!;

        Assert.Equal(("a", "b", 5), (result.Required, result.RequiredWithInitializer, result.Other));
    }

    [Fact]
    public void SetterOfMissingMemberIsNotCalled()
    {
        var result = Read<WithFallback>();

        Assert.Equal("Item 7", result.Label);
        Assert.Equal(0, result.SetCount);
    }

    [Fact]
    public void RequiredSetterOfMissingMemberIsNotCalled()
    {
        // The setter throws if it is called with null.
        var result = Read<WithValidatingSetter>();

        Assert.Equal(7, result.Int);
        Assert.Null(result.Required);
    }

    [Fact]
    public void ConstructorIsCalledOnce()
    {
        CountingConstructor.Count = 0;

        Read<CountingConstructor>();

        Assert.Equal(1, CountingConstructor.Count);
    }

    [Fact]
    public void InheritedInitMembersAreSet()
    {
        var result = Serialize(new WithInt(7)).DeserializeSlow<DerivedWithInit>()!;

        Assert.Equal((7, 2), (result.Int, result.Other));
    }

    [Fact]
    public void InitMembersOfStructsAreSet()
    {
        Assert.Equal(7, Read<StructWithInit>().Int);
        Assert.Equal(7, Read<StructWithInit?>()!.Value.Int);
    }

    [Fact]
    public void RequiredMembersOfStructsAreSet()
    {
        var implicitConstructor = Read<RequiredStruct>();
        var declaredConstructor = Read<RequiredStructWithConstructor>();

        Assert.Equal((7, 0), (implicitConstructor.Int, implicitConstructor.Other));
        Assert.Equal((7, 5), (declaredConstructor.Int, declaredConstructor.Other));
        Assert.Equal(7, Read<RequiredStruct?>()!.Value.Int);
    }

    [Fact]
    public void InitAndRequiredMembersOfGenericTypesAreSet()
    {
        var data = Serialize(new GenericSource { A = 1, B = "b", C = 3 });

        var constrained = data.DeserializeSlow<Constrained<int, string>>()!;
        var nested = data.DeserializeSlow<Outer<int>.Inner<string>>()!;
        var inherited = data.DeserializeSlow<DerivedFromGeneric>()!;
        var shadowed = data.DeserializeSlow<Shadowing<int>.Inner<string>>()!;

        Assert.Equal((1, "b", 3L, 4), (constrained.A, constrained.B, constrained.C, constrained.Missing));
        Assert.Equal((1, "b", 3L), (nested.A, nested.B, nested.C));
        Assert.Equal((1, "b"), (inherited.A, inherited.B));
        Assert.Equal((1, "b"), (shadowed.A, shadowed.B));
    }

    [Fact]
    public void RequiredMembersOfTypesWithAllMembersConstructorAreSetIfTheyAreInTheData()
    {
        var missing = Read<RequiredWithConstructor>();
        var present = Serialize(new RequiredSource { Int = 1, Required = "a" }).DeserializeSlow<RequiredWithConstructor>()!;

        Assert.Equal((7, "from constructor"), (missing.Int, missing.Required));
        Assert.Equal((1, "a"), (present.Int, present.Required));
    }

    [Fact]
    public void ConstructorParametersGetTheirDefaultValue()
    {
        var expected = new WithParameterDefaults(7);

        Assert.Equal(expected, Read<WithParameterDefaults>());
    }

    [Fact]
    public void ConstructorParametersWithoutDefaultValueGetTheDefaultOfTheirType()
    {
        Assert.Equal(new WithoutParameterDefaults(7, null!, 0), Read<WithoutParameterDefaults>());
    }

    [Fact]
    public void FirstMemberOfEmptyClassCanHaveIdZero()
    {
        var result = Serialize(new WithoutMembers()).DeserializeSlow<WithIdZero>()!;

        Assert.Equal([], result.List);
    }

    [Fact]
    public void NegativeZeroParameterDefaultKeepsItsSign()
    {
        var result = Read<WithNegativeZeroDefaults>();

        Assert.True(double.IsNegative(result.Double));
        Assert.True(float.IsNegative(result.Float));
    }

    [Fact]
    public void StoredNullIsNotReplaced()
    {
        var result = Serialize(new WithoutParameterDefaults(1, null!, 0)).DeserializeSlow<StoredNull>()!;

        Assert.Null(result.List);
    }
}

[BonObject]
public sealed class WithInitializers
{
    public WithInitializers() => SetByConstructor = 3;

    [BonMember(1)] public int Int { get; set; } = 1;
    [BonMember(2)] public List<int> List { get; set; } = [];
    [BonMember(3)] public string InitOnly { get; init; } = "init";
    [BonMember(4)] public int Field = 2;
    [BonMember(5)] public int SetByConstructor { get; set; }
    [BonMember(6)] public string? WithoutInitializer { get; set; }
}

[BonObject]
public struct StructWithInitializer
{
    public StructWithInitializer() { }

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public int Other { get; set; } = 5;
}

[BonObject]
public sealed class WithRequiredMember
{
    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public required string Required { get; init; }
    [BonMember(3)] public required string RequiredWithInitializer { get; init; } = "initializer";
    [BonMember(4)] public int Other { get; set; } = 5;
}

[BonObject]
public sealed class RequiredSource
{
    [BonMember(1)] public long Int { get; set; }
    [BonMember(2)] public string Required { get; set; } = "";
    [BonMember(3)] public string RequiredWithInitializer { get; set; } = "";
}

[BonObject]
public sealed class WithFallback
{
    private string? _label;

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public string Label { get => _label ?? $"Item {Int}"; set { _label = value; SetCount++; } }

    public int SetCount { get; private set; }
}

[BonObject]
public sealed class WithValidatingSetter
{
    private readonly string _required = null!;

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public required string Required { get => _required; init => _required = value ?? throw new ArgumentNullException(nameof(value)); }
}

[BonObject]
public sealed class CountingConstructor
{
    public static int Count { get; set; }

    public CountingConstructor() => Count++;

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public int Other { get; set; }
}

public class BaseWithInit
{
    [BonMember(1)] public int Int { get; init; }
}

[BonObject]
public sealed class DerivedWithInit : BaseWithInit
{
    [BonMember(2)] public int Other { get; init; } = 2;
}

[BonObject]
public readonly struct StructWithInit
{
    [BonMember(1)] public int Int { get; init; }
    [BonMember(2)] public int Other { get; init; }
}

[BonObject]
public struct RequiredStruct
{
    [BonMember(1)] public required int Int { get; set; }
    [BonMember(2)] public required int Other { get; init; }
}

[BonObject]
public readonly struct RequiredStructWithConstructor
{
    public RequiredStructWithConstructor() { }

    [BonMember(1)] public required int Int { get; init; }
    [BonMember(2)] public required int Other { get; init; } = 5;
}

[BonObject]
public sealed class GenericSource
{
    [BonMember(1)] public long A { get; set; }
    [BonMember(2)] public string B { get; set; } = "";
    [BonMember(3)] public int C { get; set; }
}

[BonObject]
public sealed class Constrained<TStruct, TClass>
    where TStruct : unmanaged
    where TClass : class, IComparable<TClass>
{
    [BonMember(1)] public TStruct A { get; init; }
    [BonMember(2)] public required TClass B { get; init; }
    [BonMember(3)] public long? C { get; init; }
    [BonMember(4)] public int Missing { get; init; } = 4;
}

public sealed class Outer<T> where T : struct
{
    [BonObject]
    public sealed class Inner<U> where U : notnull
    {
        [BonMember(1)] public T A { get; init; }
        [BonMember(2)] public U B { get; init; } = default!;
        [BonMember(3)] public long C { get; init; }
    }
}

public sealed class Shadowing<T> where T : struct
{
    // The type parameter of the nested type has the same name as that of the outer type.
#pragma warning disable CS0693
    [BonObject]
    public sealed class Inner<T> where T : class, IComparable<T>
    {
        [BonMember(1)] public int A { get; init; }
        [BonMember(2)] public required T B { get; init; }
    }
#pragma warning restore CS0693
}

public class GenericBase<T> where T : new()
{
    [BonMember(1)] public T A { get; init; } = new();
}

[BonObject]
public sealed class DerivedFromGeneric : GenericBase<int>
{
    [BonMember(2)] public string B { get; init; } = "";
}

[BonObject]
public sealed class RequiredWithConstructor
{
    // The unused parameter is what is tested: it has the name of a required member.
#pragma warning disable IDE0060, IDE0290
    public RequiredWithConstructor(int @int, string required = "parameter")
    {
        Int = @int;
        Required = "from constructor";
    }
#pragma warning restore IDE0060, IDE0290

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public required string Required { get; set; }
}

public enum Shade
{
    Light = -1,
    Dark = 1,
}

[BonObject]
public sealed record class WithParameterDefaults(
    [property: BonMember(1)] int Int,
    [property: BonMember(2)] bool Bool = true,
    [property: BonMember(3)] string String = "a \"quoted\"\nline",
    [property: BonMember(4)] char Char = '\'',
    [property: BonMember(5)] byte Byte = 200,
    [property: BonMember(6)] short Short = -3,
    [property: BonMember(7)] long Long = long.MinValue,
    [property: BonMember(8)] ulong ULong = ulong.MaxValue,
    [property: BonMember(9)] float Float = float.NaN,
    [property: BonMember(10)] double Double = 1e300,
    [property: BonMember(11)] decimal Decimal = 0.1234567890123456789m,
    [property: BonMember(12)] Shade Shade = Shade.Light,
    [property: BonMember(13)] Shade? NullableShade = Shade.Dark,
    [property: BonMember(14)] int? NullableInt = -5,
    [property: BonMember(15)] double Infinity = double.NegativeInfinity);

[BonObject]
public sealed record class WithoutParameterDefaults(
    [property: BonMember(1)] int Int,
    [property: BonMember(2)] List<int> List,
    [property: BonMember(3)] int Other);

[BonObject]
public sealed class WithoutMembers;

[BonObject]
public sealed class WithIdZero
{
    [BonMember(0)] public List<int> List { get; set; } = [];
}

[BonObject]
public sealed record class WithNegativeZeroDefaults(
    [property: BonMember(1)] int Int,
    [property: BonMember(2)] double Double = -0.0,
    [property: BonMember(3)] float Float = -0f);

[BonObject]
public sealed class StoredNull
{
    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public List<int> List { get; set; } = [];
}
