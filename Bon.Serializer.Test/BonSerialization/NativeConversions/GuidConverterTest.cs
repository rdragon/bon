namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

public sealed class GuidConverterTest : BonSerializerTestBase
{
    private const string Text = "01020304-0506-0708-090a-0b0c0d0e0fff";

    private static readonly Guid Value = new(Text);

    [Fact]
    public void GuidToString()
    {
        DeserializeSlow(Value, Text);
        DeserializeFast((Guid?)Value, Text);
        DeserializeFast((Guid?)null, (string?)null);
    }

    [Theory]
    [InlineData(Text)]
    [InlineData("01020304-0506-0708-090A-0B0C0D0E0FFF")]
    [InlineData("0102030405060708090a0b0c0d0e0fff")]
    [InlineData("{01020304-0506-0708-090a-0b0c0d0e0fff}")]
    [InlineData(" 01020304-0506-0708-090a-0b0c0d0e0fff ")]
    public void StringToGuid(string text)
    {
        DeserializeSlow(text, Value);
        DeserializeSlow(text, (Guid?)Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1")]
    public void StringThatIsNotAGuidBecomesDefault(string? text)
    {
        DeserializeSlow(text, Guid.Empty);
        DeserializeSlow(text, (Guid?)null);
    }

    [Fact]
    public void GuidAndBytesAreInterchangeable()
    {
        var bytes = Value.ToByteArray();

        Assert.Equal(bytes, Serialize(Value).DeserializeSlow<byte[]>());
        Assert.Equal(bytes, Serialize(Value).DeserializeSlow<List<byte>>());
        Assert.Equal(bytes.Select(x => (int)x), Serialize(Value).DeserializeSlow<int[]>());
        Assert.Null(Serialize((Guid?)null).DeserializeFast<byte[]>());
        Assert.Equal(Value, Serialize(bytes).DeserializeSlow<Guid>());
        Assert.Equal(Value, Serialize(bytes).DeserializeSlow<Guid?>());
    }

    [Fact]
    public void BytesOfAnotherLengthBecomeDefault()
    {
        byte[][] values = [[], new byte[15], new byte[17], new byte[10_000], Value.ToByteArray()];

        Assert.Equal([Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, Value], Serialize(values).DeserializeSlow<Guid[]>()!);
        Assert.Equal([null, null, null, null, Value], Serialize(values).DeserializeSlow<Guid?[]>()!);
    }

    [Fact]
    public void GuidReadAsOtherTypeIsDefault()
    {
        DeserializeSlow(Value, 0);
        DeserializeSlow(Value, (bool?)null);
        DeserializeSlow(Value, default(DateTime));
        Assert.Null(Serialize(Value).DeserializeSlow<Dictionary<int, int>>());
        DeserializeSlow(5, Guid.Empty);
        DeserializeSlow('a', (Guid?)null);
    }

    [Fact]
    public void GuidMembersAreConverted()
    {
        var result = Serialize(new StoredGuids { A = Value, B = Value, C = Value, D = Value, Last = 7 }).DeserializeSlow<ReadGuids>()!;

        Assert.Equal(Text, result.A);
        Assert.Equal(Value.ToByteArray(), result.B);
        // An incompatible member keeps its initializer.
        Assert.Equal(1, result.C);
        Assert.Equal(1, result.D[1]);
        Assert.Equal(7, result.Last);
    }

    [Fact]
    public void StringMemberIsReadAsGuid() =>
        DeserializeSlow(new WithNullableString(Text), new WithGuid(Value));
}

[BonObject]
public sealed class StoredGuids
{
    [BonMember(1)] public Guid A { get; set; }
    [BonMember(2)] public Guid? B { get; set; }
    [BonMember(3)] public Guid C { get; set; }
    [BonMember(4)] public Guid D { get; set; }
    [BonMember(5)] public int Last { get; set; }
}

[BonObject]
public sealed class ReadGuids
{
    [BonMember(1)] public string A { get; set; } = "init";
    [BonMember(2)] public byte[] B { get; set; } = [];
    [BonMember(3)] public int C { get; set; } = 1;
    [BonMember(4)] public Dictionary<int, int> D { get; set; } = new() { [1] = 1 };
    [BonMember(5)] public int Last { get; set; }
}
