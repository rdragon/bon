using System.Text.Json.Nodes;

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
        RequireFailure(() => BonSerializer.BonToJson(bytes));
        RequireFailure(() => BonSerializer.DescribeHeader(bytes));
        RequireFailure(() => BonSerializer.DescribeSchema(bytes));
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
        RequireFailure(() => BonSerializer.BonToJson(bytes));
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

    [Fact]
    public void JsonTextHasALowerMaximumDepth()
    {
        // The JSON object around the body is the first of the 1000 levels.
        var deepest = GetNestedTurtles(999);
        var tooDeep = GetNestedTurtles(1_000);

        Assert.Equal(deepest, BonSerializer.JsonToBon(BonSerializer.BonToJson(deepest)));
        RequireFailure(() => BonSerializer.BonToJson(tooDeep));
        Assert.NotNull(BonSerializer.BonToJson(new MemoryStream(tooDeep))["body"]);
    }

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

    [Fact]
    public void JsonObjectThatIsTooDeepIsNotSerialized()
    {
        // The JSON is not parsed from text, so there is no maximum depth.
        var jsonObject = BonSerializer.BonToJson(new MemoryStream(BonSerializer.Serialize<Turtle?>(null)));
        JsonArray? body = null;

        for (var i = 0; i < TooDeep; i++)
        {
            body = new JsonArray(i, body);
        }

        jsonObject["body"] = body;

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(new MemoryStream(), jsonObject));
        Assert.Equal("The JSON is nested too deeply.", exception.Message);
    }

    private static void RequireFailure(Func<object?> action)
    {
        var exception = Assert.Throws<DeserializationFailedException>(action);
        Assert.Contains("nested too deeply", exception.Message);
    }
}
