using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests messages that contain the layouts themselves. These are written by a serializer without a layout file.
/// </summary>
public sealed class SelfContainedTest : BonSerializerTestBase
{
    private const byte Marker = 0;
    private const byte IntType = (byte)SchemaType.Int;
    private const byte Record = (byte)SchemaType.Record;
    private const byte NullableRecord = (byte)SchemaType.NullableRecord;
    private const byte Union = (byte)SchemaType.Union;
    private const byte ArrayType = (byte)SchemaType.Array;

    private readonly BonSerializer _serializer = BonSerializer.Create(new TestBonSerializerContext());

    private static byte[] DogBytes => [Marker, 5, NullableRecord, 1, 1, 1, IntType, NOT_NULL, Age, 0, 0, 0];

    [Fact] public void HeaderContainsLayout() => Assert.Equal(DogBytes, _serializer.Serialize(Dog));

    [Fact]
    public void RecursiveTypeRefersToItsOwnLayout() =>
        Assert.Equal([Marker, 8, NullableRecord, 1, 2, 1, IntType, 2, NullableRecord, 1, NULL], _serializer.Serialize<Turtle?>(null));

    [Fact]
    public void LayoutsAreNumberedInOrderOfFirstUse() =>
        Assert.Equal(
            [Marker, 19, Union, 1, 2, 1, Record, 2, 2, Record, 3, 1, 1, IntType, 2, 1, Union, 1, 2, Union, 1, NULL],
            _serializer.Serialize<INode?>(null));

    [Fact]
    public void MessageWithoutLayoutsHasNormalHeader()
    {
        Assert.Equal(BonSerializer.Serialize("a"), _serializer.Serialize("a"));
        Assert.Equal(BonSerializer.Serialize(5), _serializer.Serialize(5));
        Assert.Equal(BonSerializer.Serialize((1, new[] { 2 })), _serializer.Serialize((1, new[] { 2 })));
    }

    [Fact]
    public void EverySerializerCanReadTheMessage()
    {
        RoundTrip(Dog);
        RoundTrip(Turtle3);
        RoundTrip(Node3);
        RoundTrip<IAnimal>(Cat);
        RoundTrip(new[] { Dog, null, OtherDog });
        RoundTrip((Dog, 3));
    }

    private void RoundTrip<T>(T value)
    {
        var bytes = _serializer.Serialize(value);
        var otherSerializer = BonSerializer.Create(new TestBonSerializerContext());

        foreach (var serializer in new[] { _serializer, otherSerializer, BonSerializer })
        {
            Assert.Equal(value, serializer.Deserialize<T>(bytes));
            Assert.Equal(value, serializer.Deserialize<T>(new MemoryStream(bytes)));
            Assert.Equal(value, serializer.Deserialize<T>(bytes.AsMemory()));
        }
    }

    [Fact]
    public void MessageCanBeReadAsAnotherType()
    {
        foreach (var serializer in new[] { _serializer, BonSerializer })
        {
            // Two messages with different layouts, which both have ID 1.
            Assert.Equal(new Cat(Age.ToString()), serializer.Deserialize<Cat>(_serializer.Serialize(Dog)));
            Assert.Equal(Tortoise3, serializer.Deserialize<Tortoise>(_serializer.Serialize(Turtle3)));
            Assert.Equal(Dog, serializer.Deserialize<Dog>(_serializer.Serialize(new Cat(Age.ToString()))));
            Assert.Equal(0, serializer.Deserialize<int>(_serializer.Serialize(Turtle3)));
        }
    }

    [Fact]
    public void DeserializersAreReused()
    {
        var bytes = _serializer.Serialize(Turtle3);
        BonSerializer.Deserialize<Tortoise>(bytes);
        var count = BonSerializer.DeserializerCount;

        BonSerializer.Deserialize<Tortoise>(bytes);

        Assert.Equal(count, BonSerializer.DeserializerCount);
    }

    [Fact]
    public void MessageWithCurrentSchemaIsReadByGeneratedCode()
    {
        var bytes = _serializer.Serialize(Dog);
        var count = BonSerializer.DeserializerCount;

        BonSerializer.Deserialize<Dog>(bytes);

        Assert.Equal(count, BonSerializer.DeserializerCount);
    }

    [Fact]
    public void StreamCanContainMultipleMessages()
    {
        var stream = new MemoryStream();
        _serializer.Serialize(stream, Dog);
        _serializer.Serialize(stream, Turtle3);
        stream.Position = 0;

        Assert.Equal(Dog, BonSerializer.Deserialize<Dog>(stream));
        Assert.Equal(Turtle3, BonSerializer.Deserialize<Turtle>(stream));
    }

    /// <summary>
    /// Such a serializer has its own layout IDs, so reading the message would give wrong values.
    /// </summary>
    [Fact]
    public void MessageThatNeedsLayoutFileIsRejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => _serializer.Deserialize<Dog>(BonSerializer.Serialize(Dog)));
        Assert.StartsWith("No layout with ID", exception.Message);
    }

    [Fact]
    public async Task SerializerKnowsNoLayouts()
    {
        await _serializer.LoadLatestLayoutsAsync();

        Assert.False(_serializer.FoundNewLayouts);
        Assert.Equal(0, _serializer.LayoutCount);
    }

    // JSON and descriptions

    [Fact]
    public void JsonContainsLayouts()
    {
        const string Json =
            """{"body":[70],"schema":{"SchemaType":"NullableRecord","LayoutId":1},"layouts":[[{"Id":1,"Schema":{"SchemaType":"Int"}}]]}""";

        foreach (var serializer in new[] { _serializer, BonSerializer })
        {
            Assert.Equal(Json, serializer.BonToJson(DogBytes));
            Assert.Equal(DogBytes, serializer.JsonToBon(Json));
        }
    }

    [Fact]
    public void JsonRoundTripOfNestedTypes()
    {
        RequireJsonRoundTrip(Turtle3);
        RequireJsonRoundTrip(Node3);
    }

    private void RequireJsonRoundTrip<T>(T value)
    {
        var bytes = _serializer.Serialize(value);

        Assert.Equal(bytes, BonSerializer.JsonToBon(BonSerializer.BonToJson(bytes)));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[[]]")]
    [InlineData("[null]")]
    [InlineData("[[null]]")]
    public void JsonWithInvalidLayoutsIsRejected(string layouts)
    {
        var json = $$"""{"body":[70],"schema":{"SchemaType":"Record","LayoutId":1},"layouts":{{layouts}}}""";

        Assert.Throws<DeserializationFailedException>(() => _serializer.JsonToBon(json));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2)]
    public void JsonWithInvalidLayoutIdIsRejected(int layoutId)
    {
        var json = JsonNode.Parse(_serializer.BonToJson(DogBytes))!;
        json["schema"]!["LayoutId"] = layoutId;

        Assert.Throws<DeserializationFailedException>(() => _serializer.JsonToBon(json.ToJsonString()));
    }

    [Fact]
    public void MessageCanBeDescribed()
    {
        Assert.Equal("Record_1?", BonSerializer.DescribeSchema(DogBytes, fullSchema: false));
        Assert.Contains("class Record_1(\n    int Member_1\n);", BonSerializer.DescribeSchema(DogBytes).ReplaceLineEndings("\n"));
        Assert.Contains("00 05 02 01 01 01 09", BonSerializer.DescribeHeader(DogBytes));
        Assert.Contains("FE 46 00 00 00", BonSerializer.DescribeBody(DogBytes));
    }

    // Invalid headers. The body consists of zeros.

    public static TheoryData<byte[], string> InvalidHeaders => new()
    {
        { [Record, 2, 1, 1, IntType], "Unknown layout ID 2." },
        { [Record, 0, 1, 1, IntType], "Layout ID out of range" },
        { [ArrayType, Record, 1, 0], "Layout 1 has no members." }, // Would give elements of zero bytes.
        { [Record, 1, 2, 1, IntType, 1, IntType], "The members of layout 1 are not in ascending order." },
        { [Record, 1, 2, 2, IntType, 1, IntType], "The members of layout 1 are not in ascending order." },
        { [Union, 1, 1, 1, Union, 1], "The members of a union must be records." }, // Would give endless recursion.
        { [Union, 1, 1, 1, IntType], "The members of a union must be records." },
        { [Marker], "Unknown schema type 0." },
        { [Record, 1, 1, 1, Record, 1], "Layout 1 starts a chain of more than 10 records that each only contain the next one." }, // A struct that contains itself.
        { [Record, 1, 2, 1, Record, 1, 2, IntType], "The data is nested too deeply." },
    };

    [Theory, MemberData(nameof(InvalidHeaders))]
    public void InvalidHeaderIsRejected(byte[] header, string expectedMessage)
    {
        byte[] bytes = [Marker, (byte)header.Length, .. header, .. new byte[20]];

        foreach (var serializer in new[] { _serializer, BonSerializer })
        {
            RequireFailure(() => serializer.Deserialize<int>(bytes));
            RequireFailure(() => serializer.BonToJson(bytes));
        }

        void RequireFailure(Func<object?> action) =>
            Assert.Equal(expectedMessage, Assert.Throws<DeserializationFailedException>(action).Message);
    }

    [Fact]
    public void TruncatedMessageIsRejected()
    {
        var bytes = _serializer.Serialize(Dog);

        for (var i = 0; i < bytes.Length; i++)
        {
            Assert.Throws<EndOfStreamException>(() => _serializer.Deserialize<Dog>(bytes[..i]));
            Assert.Throws<EndOfStreamException>(() => _serializer.Deserialize<Cat>(bytes[..i]));
        }
    }

    [Fact]
    public void TruncatedHeaderIsReportedAsEndOfData()
    {
        var bytes = _serializer.Serialize(Dog)[..4];

        var exception = Assert.Throws<EndOfStreamException>(() => _serializer.Deserialize<Dog>(bytes));
        Assert.Equal("Unable to read beyond the end of the stream.", exception.Message);
    }

    /// <summary>
    /// The second header does not fit in the first buffer of the reader.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void HeaderCanComeFromAnyStream(int memberCount)
    {
        var bytes = CreateMessage(Record, [(memberCount, [IntType])], new byte[4 * memberCount]);

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(0, _serializer.Deserialize<int>(new MemoryStream(bytes)));
            Assert.Equal(0, _serializer.Deserialize<int>(new NotSeekableStream(bytes)));
            Assert.Equal(0, _serializer.Deserialize<int>(bytes));
        }
    }

    [Fact]
    public void KnownHeaderIsNotCopied()
    {
        var bytes = CreateMessage(Record, [(1000, [IntType])], new byte[4000]);
        _serializer.Deserialize<int>(bytes);

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        _serializer.Deserialize<int>(bytes);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, 0, 1000);
    }

    /// <summary>
    /// A union with the members 2, 4 and 6, which contain an int, a string and a byte.
    /// </summary>
    private static string CreateUnionJson(int id, string value)
    {
        static string Member(int id, string schema) => $$$"""{"Id":{{{id}}},"Schema":{{{{schema}}}}}""";
        static string Record(int layoutId) => $"\"SchemaType\":\"Record\",\"LayoutId\":{layoutId}";

        var union = $"[{Member(2, Record(2))},{Member(4, Record(3))},{Member(6, Record(4))}]";
        var records = string.Join(",", new[] { "Int", "String", "Byte" }.Select(type => $"[{Member(1, $"\"SchemaType\":\"{type}\"")}]"));

        return $$$"""{"body":[{{{id}}},[{{{value}}}]],"schema":{"SchemaType":"Union","LayoutId":1},"layouts":[{{{union}}},{{{records}}}]}""";
    }

    [Theory]
    [InlineData(2, "70")]
    [InlineData(4, "\"a\"")]
    [InlineData(6, "7")]
    public void EveryMemberOfUnionIsFound(int id, string value)
    {
        var json = CreateUnionJson(id, value);

        Assert.Equal(json, _serializer.BonToJson(_serializer.JsonToBon(json)));

        // Every member is skipped in its own way, so all bytes are only read if the right one is found.
        Assert.Equal(0, _serializer.Deserialize<int>(_serializer.JsonToBon(json)));
        Assert.Null(_serializer.Deserialize<IUnionWithOtherIds>(_serializer.JsonToBon(json)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public void UnknownMemberOfUnionIsRejected(int id)
    {
        var expected = $"Unknown union ID {id}.";
        var bytes = _serializer.JsonToBon(CreateUnionJson(2, "70"));
        bytes[^5] = (byte)id; // The body is the ID, followed by the int.

        Assert.Equal(expected, Assert.Throws<DeserializationFailedException>(() => _serializer.BonToJson(bytes)).Message);
        Assert.Equal(expected, Assert.Throws<DeserializationFailedException>(() => _serializer.Deserialize<int>(bytes)).Message);
        Assert.Equal(expected, Assert.Throws<DeserializationFailedException>(() => _serializer.Deserialize<IUnionWithOtherIds>(bytes)).Message);
        Assert.Equal(expected, Assert.Throws<InvalidOperationException>(() => _serializer.JsonToBon(CreateUnionJson(id, "70"))).Message);
    }

    [Fact]
    public void EmptyHeaderIsRejected() =>
        Assert.Throws<EndOfStreamException>(() => _serializer.Deserialize<int>([Marker, 0, 1, 2, 3, 4]));

    /// <summary>
    /// A stack overflow or an endless loop would abort the test run.
    /// </summary>
    [Fact]
    public void CorruptMessagesNeverHarmTheProcess()
    {
        var random = new Random(1);
        byte[][] messages = [_serializer.Serialize(Node3), _serializer.Serialize(Turtle3), _serializer.Serialize(new[] { Dog })];

        for (var i = 0; i < 20_000; i++)
        {
            var bytes = messages[i % messages.Length].ToArray();

            for (var j = random.Next(1, 4); j > 0; j--)
            {
                bytes[random.Next(2, bytes.Length)] = (byte)random.Next(random.Next(2) == 0 ? 8 : 256);
            }

            Try(() => _serializer.Deserialize<INode>(bytes));
            Try(() => _serializer.Deserialize<Tortoise>(bytes));
            Try(() => _serializer.Deserialize<Dog[]>(bytes));
            Try(() => _serializer.BonToJson(bytes));
        }

        static void Try(Func<object?> action)
        {
            try
            {
                action();
            }
            catch (Exception exception) when (
                exception is DeserializationFailedException or InvalidOperationException or EndOfStreamException or ArgumentException)
            {
            }
        }
    }

    // Headers that are valid, but that are made to harm the process

    /// <summary>
    /// Returns a self-contained message with a schema that refers to the first layout. The body consists of the provided bytes.
    /// </summary>
    private static byte[] CreateMessage(byte schemaType, (int Count, byte[] Schema)[] layouts, params byte[] body)
    {
        using var header = new BonWriter();
        header.Write(schemaType);
        header.Write((byte)1);

        foreach (var (count, schema) in layouts)
        {
            IntSerializer.Write(header, count);

            for (var i = 1; i <= count; i++)
            {
                IntSerializer.Write(header, i);
                header.Write(schema.AsSpan());
            }
        }

        var headerBytes = header.ToArray();
        using var writer = new BonWriter();
        writer.Write(Marker);
        IntSerializer.Write(writer, headerBytes.Length);
        writer.Write(headerBytes.AsSpan());
        writer.Write(body.AsSpan());

        return writer.ToArray();
    }

    private static void RequireFewAllocations(Action action)
    {
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        action();
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, 0, 10_000_000);
    }

    [Fact]
    public void SkippingManyReferencesToALargeUnionTakesLittleMemory()
    {
        // A record with 1000 unions, that each have 1000 implementations.
        var bytes = CreateMessage(
            Record,
            [(1000, [Union, 2]), (1000, [Record, 3]), (1, [IntType])],
            [.. Enumerable.Repeat(NULL, 1000)]);

        RequireFewAllocations(() => Assert.Equal(0, _serializer.Deserialize<int>(bytes)));
    }

    [Fact]
    public void SkippingALargeRecursiveRecordTakesLittleMemory()
    {
        // Every value contains another one as its first member. The data is truncated before the second member.
        var bytes = CreateMessage(NullableRecord, [(10_000, [NullableRecord, 1])], [.. Enumerable.Repeat(NOT_NULL, 500)]);

        RequireFewAllocations(() => Assert.Throws<EndOfStreamException>(() => _serializer.Deserialize<int>(bytes)));
        RequireFewAllocations(() => Assert.Throws<EndOfStreamException>(() => _serializer.BonToJson(bytes)));
    }

    /// <summary>
    /// Returns a message with an array. Every element is a chain of records that each only contain the next one, and takes up one byte.
    /// </summary>
    private static byte[] CreateMessageWithChains(int chainLength, int elementCount)
    {
        // All layouts have a single member with ID 1. The last one contains a byte.
        IEnumerable<byte> layouts = Enumerable.Range(2, chainLength - 1).SelectMany(next => new byte[] { 1, 1, Record, (byte)next });
        byte[] header = [ArrayType, Record, 1, .. layouts, 1, 1, (byte)SchemaType.Byte];

        return [Marker, (byte)header.Length, .. header, (byte)elementCount, .. new byte[elementCount]];
    }

    [Fact]
    public void LongChainOfRecordsIsRejected()
    {
        // Otherwise a single byte could be read as thousands of objects.
        var bytes = CreateMessageWithChains(chainLength: 11, elementCount: 2);

        RequireFailure(() => _serializer.Deserialize<Turtle[]>(bytes));
        RequireFailure(() => _serializer.Deserialize<int>(bytes));
        RequireFailure(() => _serializer.BonToJson(bytes));

        static void RequireFailure(Func<object?> action) =>
            Assert.Contains("more than 10 records", Assert.Throws<DeserializationFailedException>(action).Message);
    }

    [Fact]
    public void LongChainInsideANullableRecordIsRejected()
    {
        // The first layout is that of the nullable record. The others are the chain, and the last one contains a byte.
        var chain = Enumerable.Range(3, 10).Select(next => (1, new byte[] { Record, (byte)next }));
        var bytes = CreateMessage(NullableRecord, [(1, [Record, 2]), .. chain, (1, [(byte)SchemaType.Byte])], NOT_NULL, 0);

        var exception = Assert.Throws<DeserializationFailedException>(() => _serializer.Deserialize<int>(bytes));
        Assert.StartsWith("Layout 2 starts a chain of more than 10 records", exception.Message);
    }

    [Fact]
    public void ShortChainOfRecordsIsAccepted()
    {
        var bytes = CreateMessageWithChains(chainLength: 10, elementCount: 2);

        Assert.Equal(2, _serializer.Deserialize<Turtle[]>(bytes)!.Length);
        Assert.Equal(0, _serializer.Deserialize<int>(bytes));
        Assert.StartsWith("""{"body":[[[[[[[[[[[0]]]]]]]]]],""", _serializer.BonToJson(bytes));
    }

    [Fact]
    public void LongChainOfStructsIsNotWritten()
    {
        // Otherwise the message could not be read anymore after one of the structs has changed.
        RequireFailure(() => _serializer.Serialize(default(Chain11)));
        RequireFailure(() => _serializer.Serialize(new Chain11[1]));
        RequireFailure(() => _serializer.Serialize(new HoldsChain11(default)));
        RequireFailure(() => _serializer.Serialize<IHoldsChain10>(new HoldsChain10(default)));

        static void RequireFailure(Func<object?> action) =>
            Assert.Contains("more than 10 structs", Assert.Throws<InvalidOperationException>(action).Message);
    }

    [Fact]
    public void ShortChainOfStructsIsWritten()
    {
        var bytes = _serializer.Serialize(default(Chain10));

        Assert.Equal(default, _serializer.Deserialize<Chain10>(bytes));
        Assert.Equal(default, _serializer.Deserialize<Chain9>(bytes));
        Assert.Equal(bytes, _serializer.JsonToBon(_serializer.BonToJson(bytes)));
    }

    [Fact]
    public void OnlyStructsCountForTheLengthOfTheChain()
    {
        RequireRoundTrip(new HoldsChain10(default));
        RequireRoundTrip<IChain10>(default(Chain10));
        RequireRoundTrip<Chain11?>(default(Chain11));

        void RequireRoundTrip<T>(T value)
        {
            var bytes = _serializer.Serialize(value);

            Assert.Equal(value, _serializer.Deserialize<T>(bytes));
            Assert.Equal(0, _serializer.Deserialize<int>(bytes)); // This reads the layouts.
            Assert.Equal(bytes, _serializer.JsonToBon(_serializer.BonToJson(bytes)));
        }
    }

    [Fact]
    public void SerializerWithLayoutFileSupportsLongChainOfStructs()
    {
        Assert.Equal(default, BonSerializer.Deserialize<Chain11>(BonSerializer.Serialize(default(Chain11))));
        Assert.Equal(default, BonSerializer.Deserialize<Chain11>(_serializer.Serialize(default(Chain10))));
    }

    [Fact]
    public void WritingNullsFromJsonTakesLittleMemory()
    {
        // The members of the record are not needed for a value that is null.
        var bytes = CreateMessage(NullableRecord, [(10_000, [IntType])], NULL);
        var json = JsonNode.Parse(_serializer.BonToJson(bytes))!;
        json["schema"] = JsonNode.Parse("""{"SchemaType":"Array","SchemaArguments":[{"SchemaType":"NullableRecord","LayoutId":1}]}""");
        json["body"] = new JsonArray(new JsonNode?[2000]);
        var stream = new MemoryStream();

        // Reading the layouts from the JSON takes some memory too, so this limit is higher than the one of RequireFewAllocations.
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        _serializer.JsonToBon(stream, json.AsObject());
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, 0, 80_000_000);
    }

    /// <summary>
    /// This takes a few milliseconds, but would take seconds if the members of the union were checked for every reference.
    /// </summary>
    [Fact]
    public void ManyReferencesToALargeUnionAreCheckedFast()
    {
        var references = Enumerable.Repeat((10_000, new byte[] { Union, 21 }), 20);
        var bytes = CreateMessage(Record, [.. references, (10_000, [Record, 22]), (1, [IntType])]);
        var stopwatch = Stopwatch.StartNew();

        _serializer.DescribeHeader(bytes);

        Assert.InRange(stopwatch.ElapsedMilliseconds, 0, 1000);
    }

    /// <summary>
    /// This takes less than 100 milliseconds, but would take seconds if the members of a union were stored in a dictionary.
    /// </summary>
    [Fact]
    public void UnionIdsThatWouldEndUpInTheSameBucketAreReadFast()
    {
        const int UnionCount = 14;
        const int MemberCount = 10_000;

        var step = new Dictionary<int, int>(MemberCount).Capacity;
        using var header = new BonWriter();
        header.Write([Record, 1]);

        // Layout 1 is a record that contains all unions. Layout 2 is the record that all members of the unions refer to.
        WriteMembers(UnionCount, i => i, i => [Union, (byte)(i + 2)]);
        WriteMembers(1, i => i, _ => [IntType]);

        for (var i = 0; i < UnionCount; i++)
        {
            WriteMembers(MemberCount, i => i * step, _ => [Record, 2]);
        }

        using var message = new BonWriter();
        message.Write(Marker);
        IntSerializer.Write(message, header.ToArray().Length);
        message.Write(header.ToArray());
        message.Write([.. Enumerable.Repeat(NULL, UnionCount)]);
        var bytes = message.ToArray();
        var stopwatch = Stopwatch.StartNew();

        Assert.Equal(0, _serializer.Deserialize<int>(bytes));

        Assert.InRange(stopwatch.ElapsedMilliseconds, 0, 1000);

        void WriteMembers(int count, Func<int, int> getId, Func<int, byte[]> getSchema)
        {
            IntSerializer.Write(header, count);

            for (var i = 1; i <= count; i++)
            {
                IntSerializer.Write(header, getId(i));
                header.Write(getSchema(i));
            }
        }
    }

    /// <summary>
    /// The number of remaining bytes is not known for such a stream, so only the maximum length prevents a huge allocation.
    /// </summary>
    [Theory]
    [InlineData(LayoutReader.MaxSelfContainedLength + 1)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)] // Is written as a number above int.MaxValue.
    public void HeaderThatIsTooLongIsRejected(int length)
    {
        using var writer = new BonWriter();
        writer.Write(Marker);
        IntSerializer.Write(writer, length);
        using var stream = new NotSeekableStream(writer.ToArray());

        RequireFewAllocations(() =>
        {
            var exception = Assert.Throws<DeserializationFailedException>(() => _serializer.Deserialize<int>(stream));
            Assert.StartsWith("The header is too long.", exception.Message);
        });
    }

    [Fact]
    public void HeaderThatWouldBeTooLongIsNotWritten()
    {
        var member = """{"Id":ID,"Schema":{"SchemaType":"Record","LayoutId":NEXT}}""";
        var layouts = Enumerable.Range(2, 40).Select(next =>
            $"[{string.Join(",", Enumerable.Range(1_000_000_000, 5000).Select(id => member.Replace("ID", id.ToString()).Replace("NEXT", next.ToString())))}]");
        var json = $$$"""{"body":[],"schema":{"SchemaType":"NullableRecord","LayoutId":1},"layouts":[{{{string.Join(",", layouts)}}},[{"Id":1,"Schema":{"SchemaType":"Int"}}]]}""";

        var exception = Assert.Throws<InvalidOperationException>(() => _serializer.JsonToBon(json));
        Assert.Contains("too long", exception.Message);
    }

    [Fact]
    public void LayoutIdsAreNeverReused()
    {
        var used = (long)int.MaxValue - 1;
        Assert.Equal(-int.MaxValue, Read().GetSchemaWithUniqueLayoutIds(ref used).LayoutId);
        Assert.Equal(int.MinValue, Read().GetSchemaWithUniqueLayoutIds(ref used).LayoutId);
        Assert.Throws<OverflowException>(() => Read().GetSchemaWithUniqueLayoutIds(ref used));

        static SelfContainedSchema Read() =>
            new LayoutReader(new LayoutStore(), new BonReader([Record, 1, 1, 1, IntType])).ReadSelfContainedSchema();
    }

    private sealed class NotSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}

[BonObject]
[BonDerivedType(100, typeof(UnionMemberWithOtherId))]
public interface IUnionWithOtherIds;

[BonObject]
public sealed class UnionMemberWithOtherId : IUnionWithOtherIds
{
    [BonMember(1)] public int Value { get; set; }
}
