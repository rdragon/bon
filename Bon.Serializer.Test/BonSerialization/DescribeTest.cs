namespace Bon.Serializer.Test.BonSerialization;

public sealed class DescribeTest : BonSerializerTestBase
{
    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    private int WithIDogLayoutId => GetLayoutId<WithIDog>();
    private int IDogLayoutId => GetLayoutId<IDog>();
    private int DogLayoutId => GetLayoutId<Dog>();

    // DescribeSchema

    [Fact]
    public void DescribesTypeAndClasses()
    {
        var text = Normalize(BonSerializer.DescribeSchema<WithIDog>());

        Assert.StartsWith($"Record_{WithIDogLayoutId}?\n\nclass Record_{WithIDogLayoutId}(\n    Union_{IDogLayoutId}? Member_1\n);\n", text);
        Assert.Contains($"class Union_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_86\n);\n", text);
        Assert.Contains($"class Record_{DogLayoutId}(\n    int Member_1\n);\n", text);
    }

    [Fact]
    public void FirstLineIsTheTypeOfCollectionsAndTuples()
    {
        Assert.Equal($"(int, string?, Record_{DogLayoutId}?)?", DescribeType<(int, string, Dog?)?>());
        Assert.Equal($"(int, Record_{DogLayoutId}?)[]?", DescribeType<(int, Dog)[]>());
    }

    private string DescribeType<T>() => Normalize(BonSerializer.DescribeSchema<T>()).Split('\n')[0];

    [Fact]
    public void DescribesClassesInsideCollectionsAndTuples() =>
        Assert.Equal(
            $"(int, Record_{DogLayoutId}?)[]?\n\nclass Record_{DogLayoutId}(\n    int Member_1\n);\n",
            Normalize(BonSerializer.DescribeSchema<(int, Dog)[]>()));

    [Fact]
    public void SchemaWithoutClassesIsOneLine()
    {
        Assert.Equal("int\n", Normalize(BonSerializer.DescribeSchema<int>()));
        Assert.Equal("ulong\n", Normalize(BonSerializer.DescribeSchema<ulong>()));
        Assert.Equal("string?\n", Normalize(BonSerializer.DescribeSchema<string>()));
        Assert.Equal("string?[]?\n", Normalize(BonSerializer.DescribeSchema<List<string>>()));
        Assert.Equal("SignedWholeNumber?[]?\n", Normalize(BonSerializer.DescribeSchema<int?[]>()));
        Assert.Equal("(int, long, string?)\n", Normalize(BonSerializer.DescribeSchema<(int, long, string)>()));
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

        Assert.Equal(BonSerializer.LayoutCount, CountOccurrences("\n" + text, "\nclass Layout_"));
        Assert.Contains($"class Layout_{DogLayoutId}(\n    int Member_1\n);", text);
        Assert.Contains($"class Layout_{IDogLayoutId}(\n    Record_{DogLayoutId} Member_{DogId}\n);", text);
    }

    [Fact]
    public void DescribesLayoutsOfALayoutFile()
    {
        var text = Normalize(BonSerializer.DescribeLayouts(LayoutFile.Bytes));

        Assert.Equal(BonSerializer.LayoutCount, CountOccurrences("\n" + text, "\nclass Layout_"));
        Assert.DoesNotContain("//", text);
        Assert.Equal(text, RemoveTypeNames(Normalize(BonSerializer.DescribeKnownLayouts())));
    }

    [Fact]
    public void ReturnsNothingForAnEmptyLayoutFile() => Assert.Equal("", BonSerializer.DescribeLayouts([]));

    [Fact]
    public void LayoutFileWithUnexpectedLayoutIdCannotBeDescribed() =>
        Assert.Throws<DeserializationFailedException>(() => BonSerializer.DescribeLayouts([1, 2, 3]));

    // Type names of the known layouts

    [Fact]
    public void ShowsTheTypesOfEachKnownLayout()
    {
        Assert.Contains(typeof(Dog).ToCSharpName(), GetTypeNames<Dog>());
        Assert.Contains(typeof(IDog).ToCSharpName(), GetTypeNames<IDog>());
        Assert.Contains(typeof(HoldsInt).ToCSharpName(), GetTypeNames<HoldsInt>());
    }

    [Fact]
    public void TypesWithTheSameLayoutAreShownTogetherInAlphabeticalOrder()
    {
        Assert.Equal(DogLayoutId, GetLayoutId<HoldsInt>());

        var names = GetTypeNames<Dog>();

        Assert.Contains(typeof(HoldsInt).ToCSharpName(), names);
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }

    [Fact]
    public void EveryTypeIsShownOnce()
    {
        var text = BonSerializer.DescribeKnownLayouts();

        Assert.DoesNotContain("NotNull<", text);
        Assert.DoesNotContain(typeof(HoldsInt).ToCSharpName() + "?", text);
    }

    /// <summary>
    /// Returns the names above the layout of the type.
    /// </summary>
    private string[] GetTypeNames<T>()
    {
        var lines = Normalize(BonSerializer.DescribeKnownLayouts()).Split('\n');
        var line = lines[System.Array.IndexOf(lines, $"class Layout_{GetLayoutId<T>()}(") - 1];

        Assert.StartsWith("// ", line);

        return line[3..].Split(", ");
    }

    private static string RemoveTypeNames(string text) =>
        string.Join('\n', text.Split('\n').Where(line => !line.StartsWith("//", StringComparison.Ordinal)));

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
