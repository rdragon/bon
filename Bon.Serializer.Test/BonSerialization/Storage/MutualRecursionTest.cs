namespace Bon.Serializer.Test.BonSerialization.Storage;

/// <summary>
/// Types that refer to each other and have the same structure share one layout. That layout has a shorter cycle than the
/// types it was created for, which should not prevent a serializer from finding the layout again.
/// </summary>
public sealed class MutualRecursionTest
{
    [Fact]
    public async Task TheLayoutIsFoundAgainInEveryRun()
    {
        var layoutFile = new FakeLayoutFile();
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile);
        var bytes = layoutFile.Bytes;

        Assert.True(first.FoundNewLayouts);

        for (int i = 0; i < 3; i++)
        {
            var next = await BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile);

            Assert.False(next.FoundNewLayouts);
            Assert.Equal(first.LayoutCount, next.LayoutCount);
            Assert.Equal(bytes, layoutFile.Bytes);
        }
    }

    [Fact]
    public async Task BothTypesHaveTheSameLayout()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FakeLayoutFile());

        Assert.Equal(serializer.GetSchema(typeof(MutualA)).LayoutId, serializer.GetSchema(typeof(MutualB)).LayoutId);
    }

    [Fact]
    public async Task ValuesCanBeRoundTripped()
    {
        var layoutFile = new FakeLayoutFile();
        await BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile);
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile);
        var value = new MutualA { B = new MutualB { A = new MutualA() } };

        var result = serializer.Deserialize<MutualA>(serializer.Serialize(value));

        Assert.NotNull(result?.B?.A);
        Assert.Null(result.B.A.B);
    }

    /// <summary>
    /// Simulates a storage that was filled by a version that did not recognize the layout and saved it twice.
    /// </summary>
    [Fact]
    public async Task DuplicateLayoutsInTheStorageAreAccepted()
    {
        var layoutFile = new FakeLayoutFile();
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile);
        var layoutId = first.GetSchema(typeof(MutualA)).LayoutId;
        var duplicate = new Layout(first.LayoutCount + 1, [new SchemaMember(1, Schema.Create(SchemaType.NullableRecord, null, first.LayoutCount + 1))]);
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        IntSerializer.WriteNull(writer);
        new LayoutWriter(writer).Write(duplicate);
        layoutFile.Bytes = [.. layoutFile.Bytes, .. stream.ToArray()];

        var second = await BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile);

        Assert.False(second.FoundNewLayouts);
        Assert.Equal(first.LayoutCount + 1, second.LayoutCount);
        Assert.Equal(layoutId, second.GetSchema(typeof(MutualA)).LayoutId);
    }
}
