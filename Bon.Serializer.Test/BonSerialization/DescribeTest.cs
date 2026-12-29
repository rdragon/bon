namespace Bon.Serializer.Test.BonSerialization;

public sealed class DescribeTest : BonSerializerTestBase
{
    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    private static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace('-', ' ');

    private int WithIDogLayoutId => GetLayoutId<WithIDog>();
    private int IDogLayoutId => GetLayoutId<IDog>();
    private int DogLayoutId => GetLayoutId<Dog>();

    // DescribeSchema(byte[])

    [Fact]
    public void DescribesLimitedSchemaOfMessage() =>
        Assert.Equal($"Record_{WithIDogLayoutId}?", BonSerializer.DescribeSchema(Serialize(WithIDog).Bytes, fullSchema: false));

    [Fact]
    public void DescribesFullSchemaOfMessage()
    {
        var text = Normalize(BonSerializer.DescribeSchema(Serialize(WithIDog).Bytes));

        Assert.StartsWith($"// {new string('-', $"Record_{WithIDogLayoutId}?".Length)}\n// Record_{WithIDogLayoutId}?\n", text);
        Assert.Contains($"class Record_{WithIDogLayoutId}(\n    Union_{IDogLayoutId}? Member_1\n);\n", text);
        Assert.Contains($"class Union_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_86\n);\n", text);
        Assert.Contains($"class Record_{DogLayoutId}(\n    int Member_1\n);\n", text);
    }

    [Fact]
    public void DescribesFullSchemaByDefault()
    {
        var bytes = Serialize(WithIDog).Bytes;

        Assert.Equal(BonSerializer.DescribeSchema(bytes, true), BonSerializer.DescribeSchema(bytes));
        Assert.NotEqual(BonSerializer.DescribeSchema(bytes), BonSerializer.DescribeSchema(bytes, false));
    }

    [Fact]
    public void LimitedSchemaDoesNotContainMembers()
    {
        var text = BonSerializer.DescribeSchema(Serialize(WithIDog).Bytes, false);

        Assert.DoesNotContain("Member_", text);
        Assert.DoesNotContain("class", text);
    }

    [Fact]
    public void DescribesLimitedSchemaOfCollectionsAndTuples()
    {
        Assert.Equal("(int, string?, Record_" + DogLayoutId + "?)?", BonSerializer.DescribeSchema<(int, string, Dog?)?>(false));
        Assert.Equal($"(int, Record_{DogLayoutId}?)[]?", BonSerializer.DescribeSchema<(int, Dog)[]>(false));
        Assert.Equal("(int, long, string?)", BonSerializer.DescribeSchema<(int, long, string)>(false));
        Assert.Equal("string?[]?", BonSerializer.DescribeSchema<List<string>>(false));
    }

    [Fact]
    public void DescribesSchemaOfNativeTypes()
    {
        Assert.Equal("string?", BonSerializer.DescribeSchema(Serialize<string?>(null).Bytes, false));
        Assert.Equal("SignedWholeNumber?[]?", BonSerializer.DescribeSchema<int?[]>(false));
    }

    [Fact]
    public void DescribesSchemaOfUnionWithAllMembers()
    {
        var text = Normalize(BonSerializer.DescribeSchema<IAnimal>());
        var unionId = GetLayoutId<IAnimal>();

        Assert.Contains($"class Union_{unionId}(\n", text);
        Assert.Contains($"Record_{DogLayoutId} Member_{DogId}", text);
        Assert.Contains($"Record_{GetLayoutId<Cat>()} Member_{CatId}", text);
    }

    [Fact]
    public void DescribesSchemaOfGenericTypeWithoutMessage()
    {
        Assert.Equal(BonSerializer.DescribeSchema(BonSerializer.Serialize<WithIDog?>(null)), BonSerializer.DescribeSchema<WithIDog>());
        Assert.Equal(BonSerializer.DescribeSchema(BonSerializer.Serialize<WithIDog?>(null), false), BonSerializer.DescribeSchema<WithIDog>(false));
    }

    [Fact]
    public void UnknownSchemaTypeCannotBeDescribed()
    {
        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.DescribeSchema([200]));

        Assert.Equal("Unknown schema type 200.", exception.Message);
    }

    [Fact]
    public void UnknownLayoutCannotBeDescribed()
    {
        var bytes = GetManualSerializer().WriteSchemaType(SchemaType.NullableRecord).WriteCompactInt(9999).ToArray();

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.DescribeSchema(bytes, false));
        Assert.Equal("No layout with ID 9999 found.", exception.Message);
        Assert.Throws<InvalidOperationException>(() => BonSerializer.DescribeSchema(bytes));
    }

    [Fact]
    public void EmptyMessageCannotBeDescribed()
    {
        Assert.Throws<EndOfStreamException>(() => BonSerializer.DescribeSchema([]));
        Assert.Throws<EndOfStreamException>(() => BonSerializer.DescribeHeader([]));
        Assert.Throws<EndOfStreamException>(() => BonSerializer.DescribeBody([]));
    }

    // DescribeHeader

    [Fact]
    public void DescribesHeaderOnSingleLine()
    {
        var bytes = Serialize(WithIDog).Bytes;
        var header = ToHex([(byte)SchemaType.NullableRecord, .. GetCompactIntBytes(WithIDogLayoutId)]);

        var expected = $"Header\nLength       {header.Split(' ').Length}\nHexadecimal  {header}\nFormatted    Record_{WithIDogLayoutId}?\n";

        Assert.Equal(expected, Normalize(BonSerializer.DescribeHeader(bytes)));
        Assert.Equal(expected, Normalize(BonSerializer.DescribeHeader(bytes, multiLineFormatting: false)));
    }

    [Fact]
    public void DescribesHeaderOnMultipleLines()
    {
        var bytes = Serialize(new[] { (1, Dog) }).Bytes;
        var header = ToHex([(byte)SchemaType.Array, (byte)SchemaType.Tuple2, (byte)SchemaType.Int, (byte)SchemaType.NullableRecord, .. GetCompactIntBytes(DogLayoutId)]);

        var expected =
            $"Header\nLength       {header.Split(' ').Length}\nHexadecimal  {header}\n" +
            $"Formatted\n{{\n    Array\n        Tuple2\n            Int\n            NullableRecord_{DogLayoutId}\n}}\n";

        Assert.Equal(expected, Normalize(BonSerializer.DescribeHeader(bytes, true)));
    }

    [Fact]
    public void HeaderDoesNotIncludeTheBody()
    {
        var text = Normalize(BonSerializer.DescribeHeader(Serialize(new[] { 1, 2, 3 }).Bytes));

        Assert.Contains("Length       2\n", text);
        Assert.Contains($"Hexadecimal  {ToHex([(byte)SchemaType.Array, (byte)SchemaType.Int])}\n", text);
        Assert.Contains("Formatted    int[]?\n", text);
    }

    // DescribeBody

    [Fact]
    public void DescribesBody()
    {
        var text = Normalize(BonSerializer.DescribeBody(Serialize(new[] { 1, 2 }).Bytes));

        Assert.Equal("Body\nLength       9\nHexadecimal  02 01 00 00 00 02 00 00 00\n", text);
    }

    [Fact]
    public void DescribesEmptyBody()
    {
        var text = Normalize(BonSerializer.DescribeBody(Serialize(new[] { 1 }).Bytes[..2]));

        Assert.Equal("Body\nLength       0\nHexadecimal  \n", text);
    }

    [Fact]
    public void HeaderAndBodyTogetherAreTheWholeMessage()
    {
        var bytes = Serialize(WithIDog).Bytes;

        var headerLength = int.Parse(Normalize(BonSerializer.DescribeHeader(bytes)).Split('\n')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);
        var bodyLength = int.Parse(Normalize(BonSerializer.DescribeBody(bytes)).Split('\n')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);

        Assert.Equal(bytes.Length, headerLength + bodyLength);
    }

    // Layouts

    [Fact]
    public void DescribesKnownLayouts()
    {
        var text = Normalize(BonSerializer.DescribeKnownLayouts());

        Assert.StartsWith("// -------------\n// KNOWN LAYOUTS\n// -------------\n\n", text);
        Assert.Equal(BonSerializer.LayoutCount, CountOccurrences(text, "\nclass Layout_"));
        Assert.Contains($"class Layout_{DogLayoutId}(\n    int Member_1\n);", text);
        Assert.Contains($"class Layout_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_{DogId}\n);", text);
    }

    [Fact]
    public void DescribesLayoutsOfALayoutFile()
    {
        var text = Normalize(BonSerializer.DescribeLayouts(LayoutFile.Bytes));

        Assert.Equal(BonSerializer.LayoutCount, CountOccurrences("\n" + text, "\nclass Layout_"));
        Assert.Contains(text, Normalize(BonSerializer.DescribeKnownLayouts()));
    }

    [Fact]
    public void ReturnsNothingForAnEmptyLayoutFile() => Assert.Equal("", BonSerializer.DescribeLayouts([]));

    [Fact]
    public void LayoutFileWithUnexpectedLayoutIdCannotBeDescribed() =>
        Assert.Throws<DeserializationFailedException>(() => BonSerializer.DescribeLayouts([1, 2, 3]));

    // Schemas

    [Fact]
    public void DescribesKnownSchemas()
    {
        var text = Normalize(BonSerializer.DescribeKnownSchemas());

        Assert.StartsWith("// -------------\n// KNOWN SCHEMAS\n// -------------\n\n", text);
        Assert.Contains(typeof(Dog).ToString(), text);
        Assert.Contains(typeof(IAnimal).ToString(), text);
    }

    [Fact]
    public void DescribesTypesOfKnownSchemasInCSharpSyntax()
    {
        BonSerializer.Serialize(new WithList([Dog]));
        BonSerializer.Serialize<List<Dog>>([Dog]);

        var text = Normalize(BonSerializer.DescribeKnownSchemas());

        Assert.Contains("System.Collections.Generic.List<Bon.Serializer.Test.BonObjects.Dog>", text);
        Assert.DoesNotContain("`", text);
        Assert.DoesNotContain("[Bon.", text);
    }

    [Fact]
    public void FiltersKnownSchemas()
    {
        var text = Normalize(BonSerializer.DescribeKnownSchemas(schema => schema.IsUnion));

        Assert.Contains(typeof(IAnimal).ToString(), text);
        Assert.DoesNotContain(typeof(Dog).ToString(), text);
    }

    [Fact]
    public void ReturnsNothingForAnEmptyFilter()
    {
        var text = Normalize(BonSerializer.DescribeKnownSchemas(_ => false));

        Assert.Equal("// -------------\n// KNOWN SCHEMAS\n// -------------\n\n\n", text);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
