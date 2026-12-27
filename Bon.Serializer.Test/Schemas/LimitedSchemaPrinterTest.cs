namespace Bon.Serializer.Test.Schemas;

public sealed class LimitedSchemaPrinterTest
{
    private static Schema Create(SchemaType schemaType, params Schema[] schemaArguments) => Schema.Create(schemaType, schemaArguments);

    private static Schema Record(int layoutId) => Schema.Create(SchemaType.Record, layoutId: layoutId);
    private static Schema NullableRecord(int layoutId) => Schema.Create(SchemaType.NullableRecord, layoutId: layoutId);
    private static Schema Union(int layoutId) => Schema.Create(SchemaType.Union, layoutId: layoutId);

    private static string Print(Schema schema) => LimitedSchemaPrinter.PrintSingleLine(schema);

    private static string PrintMultiLine(Schema schema, string indentation = "") =>
        LimitedSchemaPrinter.PrintMultiLine(schema, indentation).ReplaceLineEndings("\n");

    // Native schemas

    [Theory]
    [InlineData(SchemaType.String, "string?")]
    [InlineData(SchemaType.Byte, "byte")]
    [InlineData(SchemaType.SByte, "sbyte")]
    [InlineData(SchemaType.Short, "short")]
    [InlineData(SchemaType.UShort, "ushort")]
    [InlineData(SchemaType.Int, "int")]
    [InlineData(SchemaType.UInt, "uint")]
    [InlineData(SchemaType.Long, "long")]
    [InlineData(SchemaType.ULong, "ulong")]
    [InlineData(SchemaType.Float, "float")]
    [InlineData(SchemaType.Double, "double")]
    [InlineData(SchemaType.NullableDecimal, "decimal?")]
    [InlineData(SchemaType.WholeNumber, "WholeNumber?")]
    [InlineData(SchemaType.SignedWholeNumber, "SignedWholeNumber?")]
    [InlineData(SchemaType.FractionalNumber, "FractionalNumber?")]
    [InlineData(SchemaType.Char, "char?")]
    [InlineData(SchemaType.Date, "date?")]
    [InlineData(SchemaType.Guid, "guid?")]
    public void PrintsNativeSchemaTypes(SchemaType schemaType, string expected)
    {
        Assert.Equal(expected, LimitedSchemaPrinter.PrintSchemaType(schemaType));
        Assert.Equal(expected, Print(Schema.Create(schemaType)));
    }

    // Custom schemas: only the layout ID is printed.

    [Fact] public void PrintsRecord() => Assert.Equal("Record_7", Print(Record(7)));
    [Fact] public void PrintsNullableRecord() => Assert.Equal("Record_7?", Print(NullableRecord(7)));
    [Fact] public void PrintsUnion() => Assert.Equal("Union_7?", Print(Union(7)));

    [Fact]
    public void DoesNotPrintTheMembersOfCustomSchemas()
    {
        var schema = Schema.Create(SchemaType.Record, null, 3, [new SchemaMember(1, Schema.Int), new SchemaMember(2, Schema.String)]);

        Assert.Equal("Record_3", Print(schema));
    }

    // Arrays and tuples

    [Fact]
    public void PrintsArray() => Assert.Equal("int[]", Print(Create(SchemaType.Array, Schema.Int)));

    [Fact]
    public void PrintsNestedArray() =>
        Assert.Equal("string?[][]", Print(Create(SchemaType.Array, Create(SchemaType.Array, Schema.String))));

    [Fact]
    public void PrintsArrayOfRecords() => Assert.Equal("Record_5?[]", Print(Create(SchemaType.Array, NullableRecord(5))));

    [Fact]
    public void PrintsTuple2() => Assert.Equal("(int, string?)", Print(Create(SchemaType.Tuple2, Schema.Int, Schema.String)));

    [Fact]
    public void PrintsNullableTuple2() =>
        Assert.Equal("(int, string?)?", Print(Create(SchemaType.NullableTuple2, Schema.Int, Schema.String)));

    [Fact]
    public void PrintsTuple3() =>
        Assert.Equal("(int, string?, Union_4?)", Print(Create(SchemaType.Tuple3, Schema.Int, Schema.String, Union(4))));

    [Fact]
    public void PrintsNullableTuple3() =>
        Assert.Equal("(int, string?, Union_4?)?", Print(Create(SchemaType.NullableTuple3, Schema.Int, Schema.String, Union(4))));

    [Fact]
    public void PrintsNestedTuples() =>
        Assert.Equal(
            "((int, long), (byte, short, double)?)[]",
            Print(Create(
                SchemaType.Array,
                Create(
                    SchemaType.Tuple2,
                    Create(SchemaType.Tuple2, Schema.Int, Schema.Long),
                    Create(SchemaType.NullableTuple3, Schema.Byte, Schema.Short, Schema.Double)))));

    // Invalid schemas

    [Theory]
    [InlineData(SchemaType.Array, 0, 1)]
    [InlineData(SchemaType.Array, 2, 1)]
    [InlineData(SchemaType.Tuple2, 1, 2)]
    [InlineData(SchemaType.Tuple2, 3, 2)]
    [InlineData(SchemaType.Tuple3, 2, 3)]
    [InlineData(SchemaType.Tuple3, 4, 3)]
    public void WrongNumberOfSchemaArgumentsIsRejected(SchemaType schemaType, int actualCount, int expectedCount)
    {
        var schema = Schema.Create(schemaType, Enumerable.Repeat(Schema.Int, actualCount).ToArray());

        var exception = Assert.Throws<DeserializationFailedException>(() => Print(schema));
        Assert.Equal(
            $"Invalid '{schemaType}' schema. Found {actualCount} schema argument(s) but expecting {expectedCount}.",
            exception.Message);
    }

    [Fact]
    public void WrongNumberOfSchemaArgumentsInNullableTupleIsRejected()
    {
        var schema = Create(SchemaType.NullableTuple2, Schema.Int);

        var exception = Assert.Throws<DeserializationFailedException>(() => Print(schema));
        Assert.Contains("Found 1 schema argument(s) but expecting 2", exception.Message);
    }

    // Multi-line

    [Fact]
    public void PrintsNativeSchemaOnOneLine() => Assert.Equal("Int\n", PrintMultiLine(Schema.Int));

    [Fact]
    public void PrintsCustomSchemaWithLayoutId() => Assert.Equal("NullableRecord_12\n", PrintMultiLine(NullableRecord(12)));

    [Fact]
    public void PrintsUnionWithLayoutId() => Assert.Equal("Union_12\n", PrintMultiLine(Union(12)));

    [Fact]
    public void PrintsSchemaArgumentsIndented() =>
        Assert.Equal(
            "Array\n    Tuple2\n        Int\n        NullableRecord_2\n",
            PrintMultiLine(Create(SchemaType.Array, Create(SchemaType.Tuple2, Schema.Int, NullableRecord(2)))));

    [Fact]
    public void PrintsSchemaArgumentsOfTuple3InOrder() =>
        Assert.Equal(
            "Tuple3\n    Byte\n    String\n    Long\n",
            PrintMultiLine(Create(SchemaType.Tuple3, Schema.Byte, Schema.String, Schema.Long)));

    [Fact]
    public void StartsWithTheProvidedIndentation() =>
        Assert.Equal(
            "  Array\n      Int\n",
            PrintMultiLine(Create(SchemaType.Array, Schema.Int), "  "));

    [Fact]
    public void MultiLineDoesNotValidateTheNumberOfSchemaArguments() =>
        Assert.Equal("Array\n    Int\n    Int\n", PrintMultiLine(Create(SchemaType.Array, Schema.Int, Schema.Int)));
}
