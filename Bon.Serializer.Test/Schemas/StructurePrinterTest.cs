namespace Bon.Serializer.Test.Schemas;

public sealed class StructurePrinterTest : BonSerializerTestBase
{
    /// <summary>
    /// Prints the structure of a schema. The schema type of the outermost schema is not part of the structure.
    /// </summary>
    private static string Print(Schema schema)
    {
        var bytes = new StructureFactory().GetBytes(schema, false);

        return new StructurePrinter(new BinaryReader(new MemoryStream(bytes))).Run().ReplaceLineEndings("\n");
    }

    private static Schema Record(int layoutId, params SchemaMember[] members) =>
        Schema.Create(SchemaType.Record, null, layoutId, members);

    [Fact]
    public void PrintsOnlyTheTitleForASchemaWithoutContents() =>
        Assert.Equal("Structure\n", Print(Schema.Int));

    [Fact]
    public void PrintsSchemaArguments() =>
        Assert.Equal(
            "Structure\n    SchemaType.Int\n    SchemaType.String\n",
            Print(Schema.Create(SchemaType.Tuple2, [Schema.Int, Schema.String])));

    [Fact]
    public void PrintsNestedSchemaArguments() =>
        Assert.Equal(
            "Structure\n    SchemaType.Tuple3\n        SchemaType.Byte\n        SchemaType.Long\n        SchemaType.Double\n",
            Print(Schema.Create(SchemaType.Array, [Schema.Create(SchemaType.Tuple3, [Schema.Byte, Schema.Long, Schema.Double])])));

    [Fact]
    public void PrintsMembers() =>
        Assert.Equal(
            "Structure\n    Member_1\n    SchemaType.Int\n    Member_5\n    SchemaType.String\n",
            Print(Record(1, new SchemaMember(1, Schema.Int), new SchemaMember(5, Schema.String))));

    [Fact]
    public void PrintsMembersOfNestedRecords() =>
        Assert.Equal(
            "Structure\n" +
            "    Member_1\n" +
            "    SchemaType.Record\n" +
            "        Member_2\n" +
            "        SchemaType.Int\n" +
            "    Member_3\n" +
            "    SchemaType.Array\n" +
            "        SchemaType.Record\n" +
            "            Member_4\n" +
            "            SchemaType.Short\n",
            Print(Record(
                1,
                new SchemaMember(1, Record(2, new SchemaMember(2, Schema.Int))),
                new SchemaMember(3, Schema.Create(SchemaType.Array, [Record(3, new SchemaMember(4, Schema.Short))])))));

    [Fact]
    public void PrintsMemberIdsOfLargeValues() =>
        Assert.Equal(
            "Structure\n    Member_295764629\n    SchemaType.Int\n",
            Print(Record(1, new SchemaMember(295764629, Schema.Int))));

    [Fact]
    public void PrintsRecursiveSchemaAsAncestor()
    {
        var inner = Schema.Create(SchemaType.NullableRecord, null, 1);
        var outer = Record(1, new SchemaMember(1, inner));
        inner.Members = outer.Members;

        Assert.Equal("Structure\n    Member_1\n    SchemaType.NullableRecord\n    Ancestor_0\n", Print(outer));
    }

    [Fact]
    public void PrintsTheDepthOfTheAncestor()
    {
        var innermost = Schema.Create(SchemaType.NullableRecord, null, 2);
        var middle = Record(2, new SchemaMember(7, innermost));
        var outer = Record(1, new SchemaMember(8, middle));
        innermost.Members = middle.Members;

        Assert.Equal(
            "Structure\n" +
            "    Member_8\n" +
            "    SchemaType.Record\n" +
            "        Member_7\n" +
            "        SchemaType.NullableRecord\n" +
            "        Ancestor_1\n",
            Print(outer));
    }

    [Fact]
    public void SameSchemaTwiceIsNotAnAncestor() =>
        Assert.Equal(
            "Structure\n" +
            "    Member_1\n" +
            "    SchemaType.Record\n" +
            "        Member_1\n" +
            "        SchemaType.Int\n" +
            "    Member_2\n" +
            "    SchemaType.Record\n" +
            "        Member_1\n" +
            "        SchemaType.Int\n",
            Print(Record(
                1,
                new SchemaMember(1, Record(2, new SchemaMember(1, Schema.Int))),
                new SchemaMember(2, Record(2, new SchemaMember(1, Schema.Int))))));

    [Fact]
    public void PrintsTheStructureOfARealRecursiveSchema()
    {
        var text = Print(BonSerializer.GetSchema(typeof(Node)));

        Assert.StartsWith("Structure\n    Member_1\n    SchemaType.Union\n", text);
        Assert.Contains("Ancestor_0", text);
        Assert.Contains("Member_2\n    SchemaType.Union\n", text);
    }

    [Fact]
    public void TruncatedStructureFails()
    {
        var bytes = new StructureFactory().GetBytes(Record(1, new SchemaMember(1, Schema.Int)), false);
        var truncated = bytes[..^2];

        Assert.ThrowsAny<EndOfStreamException>(() => new StructurePrinter(new BinaryReader(new MemoryStream(truncated))).Run());
    }

    [Fact]
    public void EqualStructuresHaveEqualPrintouts()
    {
        var left = Record(1, new SchemaMember(1, Schema.Int));
        var right = Record(9, new SchemaMember(1, Schema.Int));

        Assert.Equal(Print(left), Print(right));
        Assert.Equal(StructureFactory.Create(left, false), StructureFactory.Create(right, false));
    }
}
