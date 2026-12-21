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
        var blob = new FakeBlob();
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), blob);
        var bytes = blob.Bytes;

        for (int i = 0; i < 3; i++)
        {
            var next = await BonSerializer.CreateAsync(new TestBonSerializerContext(), blob);

            Assert.True(first.FoundNewLayouts);
            Assert.False(next.FoundNewLayouts);
            Assert.Equal(first.LayoutCount, next.LayoutCount);
            Assert.Equal(bytes, blob.Bytes);
        }
    }

    [Fact]
    public async Task BothTypesHaveTheSameLayout()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FakeBlob());

        Assert.Equal(serializer.GetSchema(typeof(MutualA)).LayoutId, serializer.GetSchema(typeof(MutualB)).LayoutId);
    }

    [Fact]
    public async Task ValuesCanBeRoundTripped()
    {
        var blob = new FakeBlob();
        await BonSerializer.CreateAsync(new TestBonSerializerContext(), blob);
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), blob);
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
        var blob = new FakeBlob();
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), blob);
        var layoutId = first.GetSchema(typeof(MutualA)).LayoutId;
        var duplicate = new Layout(first.LayoutCount + 1, [new SchemaMember(1, Schema.Create(SchemaType.NullableRecord, null, first.LayoutCount + 1))]);
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        IntSerializer.WriteNull(writer);
        new LayoutWriter(writer).Write(duplicate);
        blob.Bytes = [.. blob.Bytes, .. stream.ToArray()];

        var second = await BonSerializer.CreateAsync(new TestBonSerializerContext(), blob);

        Assert.False(second.FoundNewLayouts);
        Assert.Equal(first.LayoutCount + 1, second.LayoutCount);
        Assert.Equal(layoutId, second.GetSchema(typeof(MutualA)).LayoutId);
    }
}
