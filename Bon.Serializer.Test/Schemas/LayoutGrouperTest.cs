namespace Bon.Serializer.Test.Schemas;

public sealed class LayoutGrouperTest
{
    private static SchemaMember Member(int id, Schema schema) => new(id, schema);

    private static Schema Ref(int layoutId, SchemaType schemaType = SchemaType.NullableRecord) =>
        Schema.Create(schemaType, null, layoutId);

    private static Dictionary<int, int> Run(params (int LayoutId, SchemaMember[] Members)[] nodes)
    {
        var grouper = new LayoutGrouper();

        foreach (var (layoutId, members) in nodes)
        {
            grouper.Add(layoutId, members);
        }

        return grouper.Run();
    }

    [Fact]
    public void NoNodes() => Assert.Empty(Run());

    [Fact]
    public void NodesWithTheSameMembersAreInTheSameGroup()
    {
        var groups = Run((1, [Member(1, Schema.Int)]), (-1, [Member(1, Schema.Int)]));

        Assert.Equal(groups[1], groups[-1]);
    }

    [Fact]
    public void DifferentMemberIdsAreInDifferentGroups()
    {
        var groups = Run((1, [Member(1, Schema.Int)]), (2, [Member(2, Schema.Int)]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void DifferentMemberSchemasAreInDifferentGroups()
    {
        var groups = Run((1, [Member(1, Schema.Int)]), (2, [Member(1, Schema.String)]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void DifferentMemberCountsAreInDifferentGroups()
    {
        var groups = Run((1, [Member(1, Schema.Int)]), (2, [Member(1, Schema.Int), Member(2, Schema.Int)]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void SchemaArgumentsArePartOfTheGroup()
    {
        var groups = Run(
            (1, [Member(1, Schema.Create(SchemaType.Array, [Schema.Int]))]),
            (2, [Member(1, Schema.Create(SchemaType.Array, [Schema.Long]))]),
            (3, [Member(1, Schema.Create(SchemaType.Array, [Schema.Int]))]));

        Assert.NotEqual(groups[1], groups[2]);
        Assert.Equal(groups[1], groups[3]);
    }

    [Fact]
    public void NullabilityOfAMemberIsPartOfTheGroup()
    {
        var groups = Run(
            (1, [Member(1, Ref(3))]),
            (2, [Member(1, Ref(3, SchemaType.Record))]),
            (3, [Member(1, Schema.Int)]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void GroupsOfReferencedNodesArePartOfTheGroup()
    {
        var groups = Run(
            (1, [Member(1, Ref(3))]),
            (2, [Member(1, Ref(4))]),
            (3, [Member(1, Schema.Int)]),
            (4, [Member(1, Schema.String)]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void ADifferenceDeepDownIsFound()
    {
        // Each of the chains 1 -> 2 -> 3 -> 4 and 11 -> 12 -> 13 -> 14 ends in a different type.
        var groups = Run(
            (1, [Member(1, Ref(2))]),
            (2, [Member(1, Ref(3))]),
            (3, [Member(1, Ref(4))]),
            (4, [Member(1, Schema.Int)]),
            (11, [Member(1, Ref(12))]),
            (12, [Member(1, Ref(13))]),
            (13, [Member(1, Ref(14))]),
            (14, [Member(1, Schema.String)]));

        Assert.NotEqual(groups[1], groups[11]);
        Assert.NotEqual(groups[2], groups[12]);
        Assert.NotEqual(groups[3], groups[13]);
        Assert.NotEqual(groups[4], groups[14]);
    }

    [Fact]
    public void RecursiveNodesWithTheSameMembersAreInTheSameGroup()
    {
        var groups = Run((1, [Member(1, Ref(1))]), (-1, [Member(1, Ref(-1))]));

        Assert.Equal(groups[1], groups[-1]);
    }

    /// <summary>
    /// This is what happens when two types that refer to each other (a class <c>A</c> with a member of type <c>B?</c> and a class <c>B</c> with a member of type <c>A?</c>) are compared to
    /// the layout that is saved for them. Both types get the same layout, and this layout refers to itself.
    /// </summary>
    [Fact]
    public void MutuallyRecursiveNodesAreInTheSameGroupAsASelfReferencingNode()
    {
        var groups = Run(
            (1, [Member(1, Ref(1))]),
            (-1, [Member(1, Ref(-2))]),
            (-2, [Member(1, Ref(-1))]));

        Assert.Equal(groups[1], groups[-1]);
        Assert.Equal(groups[1], groups[-2]);
    }

    [Fact]
    public void RecursionOfDifferentLengthsIsInTheSameGroup()
    {
        var groups = Run(
            (1, [Member(1, Ref(2))]),
            (2, [Member(1, Ref(3))]),
            (3, [Member(1, Ref(1))]),
            (4, [Member(1, Ref(5))]),
            (5, [Member(1, Ref(4))]));

        Assert.Single(groups.Values.Distinct());
    }

    [Fact]
    public void RecursiveNodesWithDifferentMembersAreInDifferentGroups()
    {
        var groups = Run(
            (1, [Member(1, Ref(1))]),
            (2, [Member(2, Ref(2))]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void RecursiveNodesThatDifferInASingleMemberAreInDifferentGroups()
    {
        // Node 1 and node 2 both refer to themselves, but only node 2 also has an int.
        var groups = Run(
            (1, [Member(1, Ref(1))]),
            (2, [Member(1, Ref(2)), Member(2, Schema.Int)]));

        Assert.NotEqual(groups[1], groups[2]);
    }

    [Fact]
    public void ACycleThatEndsInADifferentTypeIsDifferent()
    {
        // Two cycles of two nodes, where one of the nodes of the second cycle has an extra member.
        var groups = Run(
            (1, [Member(1, Ref(2))]),
            (2, [Member(1, Ref(1))]),
            (3, [Member(1, Ref(4))]),
            (4, [Member(1, Ref(3)), Member(2, Schema.Int)]));

        Assert.Equal(groups[1], groups[2]);
        Assert.NotEqual(groups[1], groups[3]);
        Assert.NotEqual(groups[2], groups[4]);
        Assert.NotEqual(groups[3], groups[4]);
    }

    [Fact]
    public void AnAddedNodeWithTheSameLayoutIdIsIgnored()
    {
        var grouper = new LayoutGrouper();
        grouper.Add(1, [Member(1, Schema.Int)]);
        grouper.Add(1, [Member(1, Schema.String)]);
        grouper.Add(2, [Member(1, Schema.Int)]);

        var groups = grouper.Run();

        Assert.Equal(groups[1], groups[2]);
    }

    [Fact]
    public void ALayoutThatIsNotKnownDoesNotFail()
    {
        var groups = Run(
            (1, [Member(1, Ref(99))]),
            (2, [Member(1, Ref(98))]),
            (3, [Member(1, Ref(99))]));

        Assert.Equal(groups[1], groups[3]);
        Assert.NotEqual(groups[1], groups[2]);
    }
}
