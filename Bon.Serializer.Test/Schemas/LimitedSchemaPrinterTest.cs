namespace Bon.Serializer.Test.Schemas;

public sealed class LimitedSchemaPrinterTest
{
    private static Schema Create(SchemaType schemaType, params Schema[] schemaArguments) => Schema.Create(schemaType, schemaArguments);

    private static Schema Record(int layoutId) => Schema.Create(SchemaType.Record, layoutId: layoutId);
    private static Schema NullableRecord(int layoutId) => Schema.Create(SchemaType.NullableRecord, layoutId: layoutId);
    private static Schema Union(int layoutId) => Schema.Create(SchemaType.Union, layoutId: layoutId);

    private static string Print(Schema schema) => LimitedSchemaPrinter.PrintSingleLine(schema);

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
    [InlineData(SchemaType.Date, "DateOnly?")]
    [InlineData(SchemaType.Guid, "Guid?")]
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
    public void PrintsArray() => Assert.Equal("int[]?", Print(Create(SchemaType.Array, Schema.Int)));

    [Fact]
    public void PrintsNestedArray() =>
        Assert.Equal("string?[]?[]?", Print(Create(SchemaType.Array, Create(SchemaType.Array, Schema.String))));

    [Fact]
    public void PrintsArrayOfRecords() => Assert.Equal("Record_5?[]?", Print(Create(SchemaType.Array, NullableRecord(5))));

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
            "((int, long), (byte, short, double)?)[]?",
            Print(Create(
                SchemaType.Array,
                Create(
                    SchemaType.Tuple2,
                    Create(SchemaType.Tuple2, Schema.Int, Schema.Long),
                    Create(SchemaType.NullableTuple3, Schema.Byte, Schema.Short, Schema.Double)))));
}
