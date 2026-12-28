namespace Bon.Serializer.Test.Schemas;

/// <summary>
/// The layout file is append-only, so a layout that cannot be read back must never be written.
/// </summary>
public sealed class LayoutWriterTest
{
    [Fact]
    public void LayoutIdOutOfRange() => RequireFailure(new Layout(0, []), "Layout ID out of range");

    [Fact]
    public void LayoutIdOfMemberOutOfRange() =>
        RequireFailure(new Layout(1, [new(1, Schema.Create(SchemaType.Record, null, -1))]), "Layout ID out of range");

    [Fact]
    public void MemberIdOutOfRange() => RequireFailure(new Layout(1, [new(-1, Schema.Int)]), "Member ID out of range");

    [Fact]
    public void MemberCountOutOfRange() => RequireFailure(new Layout(1, CreateMembers(10_001)), "Member count out of range");

    [Fact]
    public void LargestLayoutCanBeReadBack()
    {
        var members = CreateMembers(10_000);
        using var writer = new BonWriter();
        WholeNumberSerializer.Write(writer, 0);
        new LayoutWriter(writer).Write(new Layout(1, members));
        var store = new LayoutStore();

        new LayoutReader(store, new BonReader(writer.ToArray())).ReadManyLayouts();

        Assert.Equal(members, Assert.Single(store.Layouts).Members);
    }

    private static SchemaMember[] CreateMembers(int count) =>
        Enumerable.Range(0, count).Select(id => new SchemaMember(id, Schema.Int)).ToArray();

    private static void RequireFailure(Layout layout, string message)
    {
        using var writer = new BonWriter();

        var exception = Assert.Throws<InvalidOperationException>(() => new LayoutWriter(writer).Write(layout));

        Assert.Equal(message, exception.Message);
    }
}
