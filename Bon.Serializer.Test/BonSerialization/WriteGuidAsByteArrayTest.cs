namespace Bon.Serializer.Test.BonSerialization;

public sealed class WriteGuidAsByteArrayTest : BonSerializerTestBase
{
    private static readonly Guid Value = new("01020304-0506-0708-090a-0b0c0d0e0fff");

    private static readonly WithNestedGuids Nested = new()
    {
        Array = [Value, Guid.Empty],
        Dictionary = new() { [Value] = [null, Value] },
        Tuple = (Value, (1, Value)),
        Child = new() { Array = [Value] },
    };

    [Fact]
    public async Task GuidIsWrittenLikeByteArray()
    {
        var serializer = await CreateAsync(new FakeLayoutFile(), true);

        Assert.Equal(serializer.Serialize(Value.ToByteArray()), serializer.Serialize(Value));
        Assert.Equal(serializer.Serialize(Value.ToByteArray()), serializer.Serialize((Guid?)Value));
        Assert.Equal(serializer.Serialize((byte[]?)null), serializer.Serialize((Guid?)null));
        Assert.Equal(serializer.Serialize(new[] { Value.ToByteArray() }), serializer.Serialize(new[] { Value }));
    }

    [Fact]
    public void SelfContainedMessagesHaveTheSameOption()
    {
        var serializer = BonSerializer.Create(new TestBonSerializerContext(), new() { WriteGuidAsByteArray = true });
        var bytes = serializer.Serialize(new WithGuid(Value));

        Assert.Equal(serializer.Serialize(Value.ToByteArray()), serializer.Serialize(Value));
        Assert.DoesNotContain("Guid", serializer.DescribeSchema(bytes));
        Assert.Equal(new WithGuid(Value), serializer.Deserialize<WithGuid>(bytes));
        Assert.Equal(new WithGuid(Value), BonSerializer.Deserialize<WithGuid>(bytes));
    }

    [Fact]
    public async Task NoLayoutContainsGuid()
    {
        var serializer = await CreateAsync(new FakeLayoutFile(), true);

        Assert.DoesNotContain(serializer.KnownLayouts, layout => layout.Members.Any(member => ContainsGuid(member.Schema)));
        Assert.Contains(BonSerializer.KnownLayouts, layout => layout.Members.Any(member => ContainsGuid(member.Schema)));
    }

    [Fact]
    public async Task NoNewLayoutsWhenCreatedAgain()
    {
        var layoutFile = new FakeLayoutFile();

        Assert.True((await CreateAsync(layoutFile, true)).FoundNewLayouts);
        Assert.False((await CreateAsync(layoutFile, true)).FoundNewLayouts);

        // The layouts with the Guid schema type are added, after which both kinds of layouts are known.
        Assert.True((await CreateAsync(layoutFile, false)).FoundNewLayouts);
        Assert.False((await CreateAsync(layoutFile, false)).FoundNewLayouts);
        Assert.False((await CreateAsync(layoutFile, true)).FoundNewLayouts);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task BothFormatsCanBeRead(bool writerOption, bool readerOption)
    {
        var layoutFile = new FakeLayoutFile();
        var writer = await CreateAsync(layoutFile, writerOption);
        var reader = await CreateAsync(layoutFile, readerOption);

        Assert.Equal(Value, reader.Deserialize<Guid>(writer.Serialize(Value)));
        Assert.Equal(Value, reader.Deserialize<Guid?>(writer.Serialize((Guid?)Value)));
        Assert.Null(reader.Deserialize<Guid?>(writer.Serialize((Guid?)null)));
        Assert.Equal(new WithGuid(Value), reader.Deserialize<WithGuid>(writer.Serialize(new WithGuid(Value))));
        Assert.Equal(new WithNullableGuid(null), reader.Deserialize<WithNullableGuid>(writer.Serialize(new WithNullableGuid(null))));

        var nested = reader.Deserialize<WithNestedGuids>(writer.Serialize(Nested))!;
        Assert.Equal(Nested.Array, nested.Array);
        Assert.Equal(Nested.Dictionary, nested.Dictionary);
        Assert.Equal(Nested.Tuple, nested.Tuple);
        Assert.Equal(Nested.Child!.Array, nested.Child!.Array);
    }

    [Fact]
    public async Task GeneratedReadersAreUsed()
    {
        var serializer = await CreateAsync(new FakeLayoutFile(), true);
        var bytes = serializer.Serialize(new WithGuid(Value));
        var expected = serializer.DeserializerCount;

        serializer.Deserialize<WithGuid>(bytes);

        Assert.Equal(expected, serializer.DeserializerCount);
    }

    private static Task<BonSerializer> CreateAsync(FakeLayoutFile layoutFile, bool writeGuidAsByteArray) =>
        BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile, new() { WriteGuidAsByteArray = writeGuidAsByteArray });

    private static bool ContainsGuid(Schema schema) =>
        schema.SchemaType == SchemaType.Guid || schema.SchemaArguments.Any(ContainsGuid);
}

[BonObject]
public sealed class WithNestedGuids
{
    [BonMember(1)] public Guid[] Array { get; set; } = [];
    [BonMember(2)] public Dictionary<Guid, List<Guid?>> Dictionary { get; set; } = [];
    [BonMember(3)] public (Guid, (int, Guid?)?) Tuple { get; set; }
    [BonMember(4)] public WithNestedGuids? Child { get; set; }
}
