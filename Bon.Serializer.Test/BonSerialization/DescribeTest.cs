namespace Bon.Serializer.Test.BonSerialization;

public sealed class DescribeTest : BonSerializerTestBase
{
    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    private int WithIDogLayoutId => GetLayoutId<WithIDog>();
    private int IDogLayoutId => GetLayoutId<IDog>();
    private int DogLayoutId => GetLayoutId<Dog>();

    // DescribeSchema

    [Fact]
    public void DescribesFullSchema()
    {
        var text = Normalize(BonSerializer.DescribeSchema<WithIDog>());

        Assert.StartsWith($"// {new string('-', $"Record_{WithIDogLayoutId}?".Length)}\n// Record_{WithIDogLayoutId}?\n", text);
        Assert.Contains($"class Record_{WithIDogLayoutId}(\n    Union_{IDogLayoutId}? Member_1\n);\n", text);
        Assert.Contains($"class Union_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_86\n);\n", text);
        Assert.Contains($"class Record_{DogLayoutId}(\n    int Member_1\n);\n", text);
    }

    [Fact]
    public void LimitedSchemaDoesNotContainMembers()
    {
        var text = BonSerializer.DescribeSchema<WithIDog>(false);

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
        Assert.Equal("string?", BonSerializer.DescribeSchema<string>(false));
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
