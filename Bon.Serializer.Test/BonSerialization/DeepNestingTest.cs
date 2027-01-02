namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// A stack overflow terminates the process, so data that is nested too deeply must result in an exception.
/// If one of these tests fails, then it is likely that the complete test run is aborted.
/// </summary>
public sealed class DeepNestingTest : BonSerializerTestBase
{
    private const int TooDeep = 1_000_000;

    private const byte ArrayType = (byte)SchemaType.Array;

    // The header

    private static byte[] GetNestedArrays(int depth) =>
        [.. Enumerable.Repeat(ArrayType, depth - 1), (byte)SchemaType.Int, NULL];

    [Fact]
    public void HeaderWithMaximumDepthIsAccepted() =>
        Assert.Equal(0, BonSerializer.Deserialize<int>(GetNestedArrays(LayoutReader.MaxSchemaDepth)));

    [Theory]
    [InlineData(LayoutReader.MaxSchemaDepth + 1)]
    [InlineData(TooDeep)]
    public void HeaderThatIsTooDeepIsRejected(int depth)
    {
        var bytes = GetNestedArrays(depth);

        RequireFailure(() => BonSerializer.Deserialize<int>(bytes));
        Assert.StartsWith("Error   The schema is nested too deeply.", BonSerializer.Describe(bytes));
    }

    [Fact]
    public void TupleHeaderThatIsTooDeepIsRejected()
    {
        var bytes = Enumerable.Repeat((byte)SchemaType.Tuple2, TooDeep).ToArray();

        RequireFailure(() => BonSerializer.Deserialize<int>(bytes));
    }

    // The body

    private byte[] GetNestedTurtles(int depth)
    {
        var stream = new MemoryStream();
        stream.Write(BonSerializer.Serialize<Turtle?>(null).AsSpan()[..^1]);

        for (var i = 0; i < depth; i++)
        {
            stream.Write([NOT_NULL, 1, 0, 0, 0]);
        }

        stream.WriteByte(NULL);

        return stream.ToArray();
    }

    private byte[] GetNestedNodes(int depth)
    {
        // Every node has a left child. The data is truncated before the first right child.
        var nodeId = BonSerializer.Serialize<INode>(new Node(Leaf1, Leaf2))[^11];
        byte[] header = BonSerializer.Serialize<INode?>(null)[..^1];

        return [.. header, .. Enumerable.Repeat(nodeId, depth)];
    }

    [Fact]
    public void BodyThatIsTooDeepIsRejected()
    {
        var bytes = GetNestedTurtles(TooDeep);

        RequireFailure(() => BonSerializer.Deserialize<Turtle>(bytes)); // Generated reader.
        RequireFailure(() => BonSerializer.Deserialize<Tortoise>(bytes)); // Reader for another layout.
        RequireFailure(() => BonSerializer.Deserialize<int>(bytes)); // Skipper.
        Assert.EndsWith($"Error   The data is nested too deeply.{Environment.NewLine}", BonSerializer.Describe(bytes));
    }

    [Fact]
    public void InterfaceThatIsNestedTooDeepIsRejected() =>
        RequireFailure(() => BonSerializer.Deserialize<INode>(GetNestedNodes(TooDeep)));

    [Fact]
    public void ReasonableDepthIsAccepted()
    {
        var turtle = BonSerializer.Deserialize<Turtle>(GetNestedTurtles(2_000));
        var depth = 0;

        for (; turtle is { }; turtle = turtle.Parent)
        {
            depth++;
        }

        Assert.Equal(2_000, depth);
    }

    /// <summary>
    /// The indentation has a maximum. Otherwise the output would have a length of 16 million here.
    /// </summary>
    [Fact]
    public void DescriptionOfDeepValueIsNotHuge() =>
        Assert.InRange(BonSerializer.Describe(GetNestedTurtles(2_000)).Length, 100_000, 400_000);

    [Fact]
    public void SerializerStillWorksAfterAFailure()
    {
        RequireFailure(() => BonSerializer.Deserialize<Turtle>(GetNestedTurtles(TooDeep)));

        RoundTripFast(Turtle3);
    }

    // Writing

    [Fact]
    public void ValueThatIsTooDeepIsNotSerialized()
    {
        Turtle? turtle = null;

        for (var i = 0; i < TooDeep; i++)
        {
            turtle = new Turtle(i, turtle);
        }

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.Serialize(turtle));
        Assert.Contains("nested too deeply", exception.Message);
    }

    private static void RequireFailure(Func<object?> action)
    {
        var exception = Assert.Throws<DeserializationFailedException>(action);
        Assert.Contains("nested too deeply", exception.Message);
    }
}
