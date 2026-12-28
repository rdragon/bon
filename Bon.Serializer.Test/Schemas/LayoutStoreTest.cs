namespace Bon.Serializer.Test.Schemas;

public sealed class LayoutStoreTest
{
    private static readonly SchemaMember[] Members1 = [new(1, Schema.Int)];
    private static readonly SchemaMember[] Members2 = [new(1, Schema.String), new(2, Schema.Int)];

    private static LayoutStore CreateStore()
    {
        var store = new LayoutStore();
        store.AddLayouts([new Layout(1, Members1)]);
        store.AddLayouts([new Layout(2, Members2)]);

        return store;
    }

    [Theory]
    [InlineData(SchemaType.Record)]
    [InlineData(SchemaType.NullableRecord)]
    [InlineData(SchemaType.Union)]
    public void GetSchema(SchemaType schemaType)
    {
        var store = CreateStore();

        foreach (var (layoutId, members) in new[] { (1, Members1), (2, Members2) })
        {
            var schema = store.GetSchema(schemaType, layoutId);

            Assert.Equal(schemaType, schema.SchemaType);
            Assert.Equal(layoutId, schema.LayoutId);
            Assert.Equal(members, schema.Members);
            Assert.Empty(schema.SchemaArguments);
            Assert.Same(schema, store.GetSchema(schemaType, layoutId));
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void UnknownLayoutIdFails(int layoutId)
    {
        var store = CreateStore();

        var exception = Assert.Throws<InvalidOperationException>(() => store.GetSchema(SchemaType.Record, layoutId));

        Assert.Equal($"No layout with ID {layoutId} found.", exception.Message);
    }

    [Fact]
    public void ClearRemovesTheSchemas()
    {
        var store = CreateStore();

        store.Clear();

        Assert.Equal(0, store.Count);
        Assert.Throws<InvalidOperationException>(() => store.GetSchema(SchemaType.Record, 1));
    }
}
