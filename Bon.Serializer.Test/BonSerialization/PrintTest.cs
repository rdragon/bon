namespace Bon.Serializer.Test.BonSerialization;

public sealed class PrintTest : BonSerializerTestBase
{
    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    private static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace('-', ' ');

    private int WithIDogLayoutId => GetLayoutId<WithIDog>();
    private int IDogLayoutId => GetLayoutId<IDog>();
    private int DogLayoutId => GetLayoutId<Dog>();

    // PrintSchema(byte[])

    [Fact]
    public void PrintsLimitedSchemaOfMessage() =>
        Assert.Equal($"Record_{WithIDogLayoutId}?", BonSerializer.PrintSchema(Serialize(WithIDog).Bytes, printFullSchema: false));

    [Fact]
    public void PrintsFullSchemaOfMessage()
    {
        var text = Normalize(BonSerializer.PrintSchema(Serialize(WithIDog).Bytes));

        Assert.StartsWith($"// {new string('-', $"Record_{WithIDogLayoutId}?".Length)}\n// Record_{WithIDogLayoutId}?\n", text);
        Assert.Contains($"class Record_{WithIDogLayoutId}(\n    Union_{IDogLayoutId}? Member_1\n);\n", text);
        Assert.Contains($"class Union_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_86\n);\n", text);
        Assert.Contains($"class Record_{DogLayoutId}(\n    int Member_1\n);\n", text);
    }

    [Fact]
    public void PrintsFullSchemaByDefault()
    {
        var bytes = Serialize(WithIDog).Bytes;

        Assert.Equal(BonSerializer.PrintSchema(bytes, true), BonSerializer.PrintSchema(bytes));
        Assert.NotEqual(BonSerializer.PrintSchema(bytes), BonSerializer.PrintSchema(bytes, false));
    }

    [Fact]
    public void LimitedSchemaDoesNotContainMembers()
    {
        var text = BonSerializer.PrintSchema(Serialize(WithIDog).Bytes, false);

        Assert.DoesNotContain("Member_", text);
        Assert.DoesNotContain("class", text);
    }

    [Fact]
    public void PrintsLimitedSchemaOfCollectionsAndTuples()
    {
        Assert.Equal("(int, string?, Record_" + DogLayoutId + "?)?", BonSerializer.PrintSchema<(int, string, Dog?)?>(false));
        Assert.Equal($"(int, Record_{DogLayoutId}?)[]", BonSerializer.PrintSchema<(int, Dog)[]>(false));
        Assert.Equal("(int, long, string?)", BonSerializer.PrintSchema<(int, long, string)>(false));
        Assert.Equal("string?[]", BonSerializer.PrintSchema<List<string>>(false));
    }

    [Fact]
    public void PrintsSchemaOfNativeTypes()
    {
        Assert.Equal("string?", BonSerializer.PrintSchema(Serialize<string?>(null).Bytes, false));
        Assert.Equal("SignedWholeNumber?[]", BonSerializer.PrintSchema<int?[]>(false));
    }

    [Fact]
    public void PrintsSchemaOfUnionWithAllMembers()
    {
        var text = Normalize(BonSerializer.PrintSchema<IAnimal>());
        var unionId = GetLayoutId<IAnimal>();

        Assert.Contains($"class Union_{unionId}(\n", text);
        Assert.Contains($"Record_{DogLayoutId} Member_{DogId}", text);
        Assert.Contains($"Record_{GetLayoutId<Cat>()} Member_{CatId}", text);
    }

    [Fact]
    public void PrintsSchemaOfGenericTypeWithoutMessage()
    {
        Assert.Equal(BonSerializer.PrintSchema(BonSerializer.Serialize<WithIDog?>(null)), BonSerializer.PrintSchema<WithIDog>());
        Assert.Equal(BonSerializer.PrintSchema(BonSerializer.Serialize<WithIDog?>(null), false), BonSerializer.PrintSchema<WithIDog>(false));
    }

    [Fact]
    public void UnknownSchemaTypeCannotBePrinted()
    {
        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.PrintSchema([200]));

        Assert.Equal("Unknown schema type 200.", exception.Message);
    }

    [Fact]
    public void UnknownLayoutCannotBePrinted()
    {
        var bytes = GetManualSerializer().WriteSchemaType(SchemaType.NullableRecord).WriteCompactInt(9999).ToArray();

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.PrintSchema(bytes, false));
        Assert.Equal("No layout with ID 9999 found.", exception.Message);
        Assert.Throws<InvalidOperationException>(() => BonSerializer.PrintSchema(bytes));
    }

    [Fact]
    public void EmptyMessageCannotBePrinted()
    {
        Assert.Throws<EndOfStreamException>(() => BonSerializer.PrintSchema([]));
        Assert.Throws<EndOfStreamException>(() => BonSerializer.PrintHeader([]));
        Assert.Throws<EndOfStreamException>(() => BonSerializer.PrintBody([]));
    }

    // PrintHeader

    [Fact]
    public void PrintsHeaderOnSingleLine()
    {
        var bytes = Serialize(WithIDog).Bytes;
        var header = ToHex([(byte)SchemaType.NullableRecord, .. GetCompactIntBytes(WithIDogLayoutId)]);

        var expected = $"Header\nLength       {header.Split(' ').Length}\nHexadecimal  {header}\nFormatted    Record_{WithIDogLayoutId}?\n";

        Assert.Equal(expected, Normalize(BonSerializer.PrintHeader(bytes)));
        Assert.Equal(expected, Normalize(BonSerializer.PrintHeader(bytes, multiLineFormatting: false)));
    }

    [Fact]
    public void PrintsHeaderOnMultipleLines()
    {
        var bytes = Serialize(new[] { (1, Dog) }).Bytes;
        var header = ToHex([(byte)SchemaType.Array, (byte)SchemaType.Tuple2, (byte)SchemaType.Int, (byte)SchemaType.NullableRecord, .. GetCompactIntBytes(DogLayoutId)]);

        var expected =
            $"Header\nLength       {header.Split(' ').Length}\nHexadecimal  {header}\n" +
            $"Formatted\n{{\n    Array\n        Tuple2\n            Int\n            NullableRecord_{DogLayoutId}\n}}\n";

        Assert.Equal(expected, Normalize(BonSerializer.PrintHeader(bytes, true)));
    }

    [Fact]
    public void HeaderDoesNotIncludeTheBody()
    {
        var text = Normalize(BonSerializer.PrintHeader(Serialize(new[] { 1, 2, 3 }).Bytes));

        Assert.Contains("Length       2\n", text);
        Assert.Contains($"Hexadecimal  {ToHex([(byte)SchemaType.Array, (byte)SchemaType.Int])}\n", text);
        Assert.Contains("Formatted    int[]\n", text);
    }

    // PrintBody

    [Fact]
    public void PrintsBody()
    {
        var text = Normalize(BonSerializer.PrintBody(Serialize(new[] { 1, 2 }).Bytes));

        Assert.Equal("Body\nLength       9\nHexadecimal  02 01 00 00 00 02 00 00 00\n", text);
    }

    [Fact]
    public void PrintsEmptyBody()
    {
        var text = Normalize(BonSerializer.PrintBody(Serialize(new[] { 1 }).Bytes[..2]));

        Assert.Equal("Body\nLength       0\nHexadecimal  \n", text);
    }

    [Fact]
    public void HeaderAndBodyTogetherAreTheWholeMessage()
    {
        var bytes = Serialize(WithIDog).Bytes;

        var headerLength = int.Parse(Normalize(BonSerializer.PrintHeader(bytes)).Split('\n')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);
        var bodyLength = int.Parse(Normalize(BonSerializer.PrintBody(bytes)).Split('\n')[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);

        Assert.Equal(bytes.Length, headerLength + bodyLength);
    }

    // Layouts

    [Fact]
    public void PrintsKnownLayouts()
    {
        var text = Normalize(BonSerializer.PrintKnownLayouts());

        Assert.StartsWith("// -------------\n// KNOWN LAYOUTS\n// -------------\n\n", text);
        Assert.Equal(BonSerializer.LayoutCount, CountOccurrences(text, "\nclass Layout_"));
        Assert.Contains($"class Layout_{DogLayoutId}(\n    int Member_1\n);", text);
        Assert.Contains($"class Layout_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_{DogId}\n);", text);
    }

    [Fact]
    public void PrintsLayoutsOfABlob()
    {
        var text = Normalize(BonSerializer.PrintLayouts(Blob.Bytes));

        Assert.Equal(BonSerializer.LayoutCount, CountOccurrences("\n" + text, "\nclass Layout_"));
        Assert.Contains(text, Normalize(BonSerializer.PrintKnownLayouts()));
    }

    [Fact]
    public void PrintsNothingForAnEmptyBlob() => Assert.Equal("", BonSerializer.PrintLayouts([]));

    [Fact]
    public void BlobWithUnexpectedLayoutIdCannotBePrinted() =>
        Assert.Throws<DeserializationFailedException>(() => BonSerializer.PrintLayouts([1, 2, 3]));

    // Schemas

    [Fact]
    public void PrintsKnownSchemas()
    {
        var text = Normalize(BonSerializer.PrintKnownSchemas());

        Assert.StartsWith("// -------------\n// KNOWN SCHEMAS\n// -------------\n\n", text);
        Assert.Contains(typeof(Dog).ToString(), text);
        Assert.Contains(typeof(IAnimal).ToString(), text);
    }

    [Fact]
    public void PrintsTypesOfKnownSchemasInCSharpSyntax()
    {
        BonSerializer.Serialize(new WithList([Dog]));
        BonSerializer.Serialize<List<Dog>>([Dog]);

        var text = Normalize(BonSerializer.PrintKnownSchemas());

        Assert.Contains("System.Collections.Generic.List<Bon.Serializer.Test.BonObjects.Dog>", text);
        Assert.DoesNotContain("`", text);
        Assert.DoesNotContain("[Bon.", text);
    }

    [Fact]
    public void FiltersKnownSchemas()
    {
        var text = Normalize(BonSerializer.PrintKnownSchemas(schema => schema.IsUnion));

        Assert.Contains(typeof(IAnimal).ToString(), text);
        Assert.DoesNotContain(typeof(Dog).ToString(), text);
    }

    [Fact]
    public void PrintsNothingForAnEmptyFilter()
    {
        var text = Normalize(BonSerializer.PrintKnownSchemas(_ => false));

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
