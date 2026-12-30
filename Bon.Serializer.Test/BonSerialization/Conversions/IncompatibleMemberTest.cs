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
    public void OtherCollectionsReadAsGuidKeepTheInitializer()
    {
        var source = new StoredCollections { A = [Object], B = new() { [1] = 2 }, C = [.. Enumerable.Range(0, 16)], D = [Object], Last = 7 };

        var result = Serialize(source).DeserializeSlow<WithInitializedGuids>()!;

        Assert.Equal(IncompatibleWithObject.InitialGuid, result.A);
        Assert.Equal(IncompatibleWithObject.InitialGuid, result.B);
        Assert.Equal(IncompatibleWithObject.InitialGuid, result.C);
        Assert.Equal(IncompatibleWithObject.InitialGuid, result.D);
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void BytesReadAsGuidAreSet()
    {
        var guid = Guid.NewGuid();
        var source = new StoredBytes { A = guid.ToByteArray(), B = [.. guid.ToByteArray()], C = [1], D = [1], Last = 7 };

        var result = Serialize(source).DeserializeSlow<WithInitializedGuids>()!;

        // The types are compatible, only the values of C and D are not a Guid.
        Assert.Equal((guid, guid, Guid.Empty, null), (result.A, result.B, result.C, result.D));
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void OtherCollectionReadAsGuidIsDefault()
    {
        Assert.Equal(Guid.Empty, Serialize(Enumerable.Range(1, 16).ToArray()).DeserializeSlow<Guid>());
        Assert.Null(Serialize(Enumerable.Range(1, 16).ToArray()).DeserializeSlow<Guid?>());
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
public sealed class StoredCollections
{
    [BonMember(1)] public List<StoredObject> A { get; set; } = [];
    [BonMember(2)] public Dictionary<int, int> B { get; set; } = [];
    [BonMember(3)] public int[] C { get; set; } = [];
    [BonMember(4)] public List<StoredObject> D { get; set; } = [];
    [BonMember(5)] public int Last { get; set; }
}

[BonObject]
public sealed class StoredBytes
{
    [BonMember(1)] public byte[] A { get; set; } = [];
    [BonMember(2)] public List<byte> B { get; set; } = [];
    [BonMember(3)] public byte[] C { get; set; } = [];
    [BonMember(4)] public byte[] D { get; set; } = [];
    [BonMember(5)] public int Last { get; set; }
}

[BonObject]
public sealed class WithInitializedGuids
{
    [BonMember(1)] public Guid A { get; set; } = IncompatibleWithObject.InitialGuid;
    [BonMember(2)] public Guid B { get; set; } = IncompatibleWithObject.InitialGuid;
    [BonMember(3)] public Guid C { get; set; } = IncompatibleWithObject.InitialGuid;
    [BonMember(4)] public Guid? D { get; set; } = IncompatibleWithObject.InitialGuid;
    [BonMember(5)] public long Last { get; set; }
}

[BonObject]
public sealed class IncompatibleWithValidatingSetter
{
    private readonly StoredObject _required = null!;

    [BonMember(1)] public int Int { get; set; }
    [BonMember(2)] public required StoredObject Required { get => _required; init => _required = value ?? throw new ArgumentNullException(nameof(value)); }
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
