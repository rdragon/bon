namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests <see cref="BonSerializer.Describe"/>. See <see cref="DescribeTest"/> for the methods that describe schemas and layouts.
/// </summary>
public sealed class DescribeMessageTest : BonSerializerTestBase
{
    private const string Separator = "\n----------------------------------------\n\n";

    private string DogName => $"Record_{GetLayoutId<Dog>()}";
    private string DogText => $"{DogName} {{ Member_1 = {Age} }}";
    private string AnimalText => $"{DogId}: {DogText}";

    private string Describe(params byte[] bytes) => BonSerializer.Describe(bytes).ReplaceLineEndings("\n");

    /// <summary>
    /// Requires that the description of the value, without the header and the classes, is as expected.
    /// </summary>
    private void Run<T>(T value, string expected)
    {
        var text = Describe(BonSerializer.Serialize(value));

        Assert.Equal(expected, text.Split("\n\n")[1].TrimEnd('\n'));
    }

    [Fact]
    public void WholeDescription()
    {
        var withDogId = GetLayoutId<WithNullableDog>();
        var bytes = BonSerializer.Serialize(WithNullableDog);
        var header = bytes[..(1 + GetCompactIntBytes(withDogId).Length)];

        var expected = $$"""
            Header  {{header.Length}} bytes  {{BitConverter.ToString(header).Replace('-', ' ')}}
            Body    6 bytes
            Type    Record_{{withDogId}}?

            Record_{{withDogId}} {
                Member_1 = {{DogText}}
            }

            class Record_{{withDogId}}(
                {{DogName}}? Member_1
            );

            class {{DogName}}(
                int Member_1
            );

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), Describe(bytes));
    }

    // Native types

    [Fact]
    public void Numbers()
    {
        Run((byte)200, "200");
        Run((sbyte)-100, "-100");
        Run((short)-30000, "-30000");
        Run((ushort)60000, "60000");
        Run(-5, "-5");
        Run(uint.MaxValue, "4294967295");
        Run(long.MinValue, "-9223372036854775808");
        Run(ulong.MaxValue, "18446744073709551615");
        Run(true, "1");
        Run((int?)-5, "-5");
        Run((ulong?)ulong.MaxValue, "18446744073709551615");
        Run((int?)null, "null");
        Run((byte?)null, "null");
    }

    [Fact]
    public void FractionalNumbers()
    {
        Run(3.7f, "3.7");
        Run(3.7, "3.7");
        Run((float?)3.7f, "3.7");
        Run((double?)3.7, "3.7");
        Run((double?)null, "null");
        Run(double.NaN, "NaN");
        Run(double.NegativeInfinity, "-Infinity");
        Run((float?)float.PositiveInfinity, "Infinity");
        Run(1.50m, "1.50");
        Run(-1.50m, "-1.50");
        Run(0.00m, "0.00");
        Run(-0.00m, "-0.00");
        Run((decimal?)null, "null");
    }

    [Fact]
    public void Text()
    {
        Run("a", "\"a\"");
        Run("", "\"\"");
        Run((string?)null, "null");
        Run("null", "\"null\"");
        Run("é😀'", "\"é😀'\"");
        Run("\"\\\r\n\t\0", """
            "\"\\\r\n\t\u0000"
            """);
        Run("\u2028\u2029", @"""\u2028\u2029""");
        Run('\u2028', @"'\u2028'");
        Run('A', "'A'");
        Run('\'', @"'\''");
        Run('"', "'\"'");
        Run('\uD83D', @"'\uD83D'");
        Run((char?)null, "null");
    }

    [Fact]
    public void OtherNativeTypes()
    {
        Run(new DateOnly(2024, 5, 1), "2024-05-01");
        Run(DateOnly.MaxValue, "9999-12-31");
        Run((DateOnly?)null, "null");
        Run(new Guid("01020304-0506-0708-090a-0b0c0d0e0fff"), "01020304-0506-0708-090a-0b0c0d0e0fff");
        Run((Guid?)null, "null");
        Run(new TimeSpan(5), "5");
    }

    // Other types

    [Fact]
    public void Records()
    {
        Run(Dog, DogText);
        Run(TwoInts, $"Record_{GetLayoutId<TwoInts>()} {{ Member_1 = {Int1}, Member_2 = {Int2} }}");
        Run<Dog?>(null, "null");
        Run(DefaultWithNullableDog, $"Record_{GetLayoutId<WithNullableDog>()} {{\n    Member_1 = null\n}}");
    }

    [Fact]
    public void Unions()
    {
        Run(IAnimal, AnimalText);
        Run<IAnimal?>(null, "null");
        Run(WithIAnimal, $"Record_{GetLayoutId<WithIAnimal>()} {{\n    Member_1 = {AnimalText}\n}}");
    }

    [Fact]
    public void Tuples()
    {
        Run((1, "a"), "(1, \"a\")");
        Run(((int, int)?)null, "null");
        Run(((int, int)?)(1, 2), "(1, 2)");
        Run(Tuple3, $"(\n    {DogText},\n    {Int},\n    {AnimalText}\n)");
    }

    [Fact]
    public void Arrays()
    {
        Run<int[]>([1, 2], "[1, 2]");
        Run<int[]>([], "[]");
        Run<int[]?>(null, "null");
        Run<Dog[]>([], "[]");
        Run<Dog?[]>([Dog, null], $"[\n    {DogText},\n    null\n]");
        Run<int[][]>([[1, 2], []], "[\n    [1, 2],\n    []\n]");
        Run(new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }, "[\n    (\"a\", 1),\n    (\"b\", 2)\n]");
    }

    [Fact]
    public void NestedLinesAreIndented() =>
        Run(
            new Dictionary<int, (int, int)[]> { [1] = [(2, 3)] },
            "[\n    (\n        1,\n        [\n            (2, 3)\n        ]\n    )\n]");

    [Fact]
    public void IndentationHasAMaximum()
    {
        Turtle? turtle = null;

        for (var i = 0; i < 30; i++)
        {
            turtle = new Turtle(i, turtle);
        }

        var lines = Describe(BonSerializer.Serialize(turtle)).Split('\n');

        Assert.Equal(40, lines.Max(line => line.Length - line.TrimStart().Length));
        Assert.Contains(lines, line => line.EndsWith("Member_1 = 0,"));
    }

    // Several messages

    [Fact]
    public void NoMessages() => Assert.Equal("", Describe([]));

    [Fact]
    public void AllMessagesAreDescribed()
    {
        var number = BonSerializer.Serialize(5);
        var text = BonSerializer.Serialize("a");

        Assert.Equal($"{Describe(number)}{Separator}{Describe(text)}", Describe([.. number, .. text]));
    }

    [Fact]
    public void ClassesAreDescribedOnce()
    {
        var dog = BonSerializer.Serialize(Dog);
        var dogs = BonSerializer.Serialize(new[] { Dog });
        var text = Describe([.. dog, .. dog, .. dogs]);

        Assert.StartsWith(Describe(dog) + Separator, text);
        Assert.Equal(3, text.Split("Header  ").Length - 1);
        Assert.Single(text.Split($"class {DogName}(").Skip(1));
    }

    // Invalid data

    [Fact]
    public void UnknownSchemaTypeIsReported() => Assert.Equal("Error   Unknown schema type 200.\n", Describe(200));

    [Fact]
    public void UnknownLayoutIsReported()
    {
        var bytes = GetManualSerializer().WriteSchemaType(SchemaType.NullableRecord).WriteCompactInt(9999).ToArray();

        Assert.Equal("Error   No layout with ID 9999 found.\n", Describe(bytes));
    }

    [Fact]
    public void EveryTruncatedMessageIsReported()
    {
        var bytes = BonSerializer.Serialize(WithIDog);

        for (var i = 1; i < bytes.Length; i++)
        {
            Assert.EndsWith("Error   Unable to read beyond the end of the stream.\n", Describe(bytes[..i]));
        }
    }

    [Fact]
    public void PartThatCouldBeReadIsDescribed()
    {
        var number = BonSerializer.Serialize(5);
        var bytes = BonSerializer.Serialize(TwoInts);
        var name = $"Record_{GetLayoutId<TwoInts>()}";
        var text = Describe([.. number, .. bytes[..^1]]);

        Assert.StartsWith(Describe(number) + Separator + "Header  ", text);
        Assert.Contains($"\n\n{name} {{ Member_1 = {Int1}, Member_2 = \n\nclass {name}(\n", text);
        Assert.EndsWith("\n);\n\nError   Unable to read beyond the end of the stream.\n", text);
    }

    [Fact]
    public void NothingIsReadAfterAnError()
    {
        var number = BonSerializer.Serialize(5);

        Assert.Equal($"{Describe(number)}{Separator}Error   Unknown schema type 200.\n", Describe([.. number, 200, .. number]));
    }
}
