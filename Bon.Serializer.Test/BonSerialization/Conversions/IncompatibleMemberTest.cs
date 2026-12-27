namespace Bon.Serializer.Test.BonSerialization.Conversions;

public sealed class IncompatibleMemberTest : BonSerializerTestBase
{
    // A member whose stored type cannot be converted to the type of the member is never set.

    private static StoredObject Object => new() { Int = 5 };

    [Fact]
    public void ObjectReadAsOtherTypesKeepsTheInitializers()
    {
        var source = new StoredObjects
        {
            A = Object, B = Object, C = Object, D = Object, E = Object, F = Object, G = Object, H = Object, Last = 7,
        };

        var result = Serialize(source).DeserializeSlow<IncompatibleWithObject>()!;

        Assert.Equal(1, result.Int);
        Assert.Equal("init", result.String);
        Assert.Equal(Shade.Dark, result.Enum);
        Assert.Equal(DateTime.MaxValue, result.DateTime);
        Assert.Equal(IncompatibleWithObject.InitialGuid, result.Guid);
        Assert.Equal([1], result.List);
        Assert.Equal((1, 2), result.Tuple);
        Assert.Equal(new Dog(3), result.Interface);
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void NumberReadAsOtherTypesKeepsTheInitializers()
    {
        var result = Serialize(new StoredNumbers { A = 1, B = 2, C = 3, D = 4, Last = 7 }).DeserializeSlow<IncompatibleWithNumber>()!;

        Assert.Equal(6, result.Object.Int);
        Assert.Equal(IncompatibleWithObject.InitialGuid, result.Guid);
        Assert.Equal([1], result.List);
        Assert.Equal(1, result.Dictionary[1]);
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void ArrayOfNumbersReadAsDictionaryKeepsTheInitializer()
    {
        var result = Serialize(new StoredArray { Array = [1, 2], Last = 7 }).DeserializeSlow<WithInitializedDictionary>()!;

        Assert.Equal(1, result.Dictionary[1]);
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void ArrayOfTuplesReadAsDictionaryIsSet()
    {
        var result = Serialize(new StoredTuples { Array = [(3, 4)], Last = 7 }).DeserializeSlow<WithInitializedDictionary>()!;

        Assert.Equal(new Dictionary<int, int> { [3] = 4 }, result.Dictionary);
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void SetterOfIncompatibleMemberIsNotCalled()
    {
        // The setter throws if it is called with null.
        var result = Serialize(new StoredNumbers { A = 1, B = 2 }).DeserializeSlow<IncompatibleWithValidatingSetter>()!;

        Assert.Equal(1, result.Int);
        Assert.Null(result.Required);
    }

    [Fact]
    public void ConstructorParameterOfIncompatibleMemberGetsItsDefaultValue()
    {
        var result = Serialize(new StoredObjects { A = Object, B = Object, C = Object }).DeserializeSlow<IncompatibleWithParameterDefaults>();

        Assert.Equal(new IncompatibleWithParameterDefaults(), result);
    }

    [Fact]
    public void IncompatibleMemberOfRecursiveTypeKeepsItsInitializer()
    {
        var source = new StoredNode { Value = Object, Next = new StoredNode { Value = Object } };

        var result = Serialize(source).DeserializeSlow<NodeWithInitializer>()!;

        Assert.Equal((1, 1), (result.Value, result.Next!.Value));
        Assert.Null(result.Next.Next);
    }

    [Fact]
    public void ValueThatCannotBeConvertedIsSetToDefault()
    {
        // The types are compatible, only this value is not a number.
        var result = Serialize(new StoredString { Value = "abc" }).DeserializeSlow<NodeWithInitializer>()!;

        Assert.Equal(0, result.Value);
    }
}

[BonObject]
public sealed class StoredObject
{
    [BonMember(1)] public int Int { get; set; } = 6;
}

[BonObject]
public sealed class StoredObjects
{
    [BonMember(1)] public StoredObject? A { get; set; }
    [BonMember(2)] public StoredObject? B { get; set; }
    [BonMember(3)] public StoredObject? C { get; set; }
    [BonMember(4)] public StoredObject? D { get; set; }
    [BonMember(5)] public StoredObject? E { get; set; }
    [BonMember(6)] public StoredObject? F { get; set; }
    [BonMember(7)] public StoredObject? G { get; set; }
    [BonMember(8)] public StoredObject? H { get; set; }
    [BonMember(9)] public int Last { get; set; }
}

[BonObject]
public sealed class IncompatibleWithObject
{
    public static Guid InitialGuid { get; } = new("11111111-2222-3333-4444-555555555555");

    [BonMember(1)] public int Int { get; set; } = 1;
    [BonMember(2)] public string String { get; set; } = "init";
    [BonMember(3)] public Shade Enum { get; set; } = Shade.Dark;
    [BonMember(4)] public DateTime DateTime { get; set; } = DateTime.MaxValue;
    [BonMember(5)] public Guid Guid { get; set; } = InitialGuid;
    [BonMember(6)] public List<int> List { get; set; } = [1];
    [BonMember(7)] public (int, int) Tuple { get; set; } = (1, 2);
    [BonMember(8)] public IAnimal Interface { get; set; } = new Dog(3);
    [BonMember(9)] public int Last { get; set; }
}

[BonObject]
public sealed class StoredNumbers
{
    [BonMember(1)] public int A { get; set; }
    [BonMember(2)] public int B { get; set; }
    [BonMember(3)] public int C { get; set; }
    [BonMember(4)] public int D { get; set; }
    [BonMember(5)] public int Last { get; set; }
}

[BonObject]
public sealed class IncompatibleWithNumber
{
    [BonMember(1)] public StoredObject Object { get; set; } = new();
    [BonMember(2)] public Guid Guid { get; set; } = IncompatibleWithObject.InitialGuid;
    [BonMember(3)] public List<int> List { get; set; } = [1];
    [BonMember(4)] public Dictionary<int, int> Dictionary { get; set; } = new() { [1] = 1 };
    [BonMember(5)] public int Last { get; set; }
}

[BonObject]
public sealed class StoredArray
{
    [BonMember(1)] public int[] Array { get; set; } = [];
    [BonMember(2)] public int Last { get; set; }
}

[BonObject]
public sealed class StoredTuples
{
    [BonMember(1)] public (int, int)[] Array { get; set; } = [];
    [BonMember(2)] public int Last { get; set; }
}

[BonObject]
public sealed class WithInitializedDictionary
{
    [BonMember(1)] public IReadOnlyDictionary<int, int> Dictionary { get; set; } = new Dictionary<int, int> { [1] = 1 };
    [BonMember(2)] public long Last { get; set; }
}

[BonObject]
public sealed class IncompatibleWithValidatingSetter
{
    private readonly StoredObject _required = null!;

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public required StoredObject Required { get => _required; init => _required = value ?? throw new ArgumentNullException(); }
}

[BonObject]
public sealed record class IncompatibleWithParameterDefaults(
    [property: BonMember(1)] int Int = 3,
    [property: BonMember(2)] string String = "parameter",
    [property: BonMember(3)] Shade Shade = Shade.Light);

[BonObject]
public sealed class StoredNode
{
    [BonMember(1)] public StoredObject? Value { get; set; }
    [BonMember(2)] public StoredNode? Next { get; set; }
}

[BonObject]
public sealed class StoredString
{
    [BonMember(1)] public string Value { get; set; } = "";
}

[BonObject]
public sealed class NodeWithInitializer
{
    [BonMember(1)] public int Value { get; set; } = 1;
    [BonMember(2)] public NodeWithInitializer? Next { get; set; }
}
