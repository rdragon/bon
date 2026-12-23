namespace Bon.SourceGeneration.Test;

/// <summary>
/// An IDE runs the generator again after every edit. The output is only updated if the definitions of the types are not equal to the
/// previous definitions, so every difference that matters for the generated code must make the definitions unequal.
/// </summary>
public sealed class IncrementalTest : DiagnosticTestBase
{
    [Theory]
    [InlineData("", "public void OnDeserialized() { }")]
    [InlineData("public void OnDeserialized() { }", "")]
    [InlineData("", "[BonMember(2)] public int Y { get; set; }")]
    [InlineData("", "public A(int x) { X = x; }")]
    [InlineData("public A(int x, int y) { } [BonMember(2)] public int Y;", "public A(int x, int y) { } [BonMember(2)] public required int Y;")]
    [InlineData("[BonMember(2)] public int Y;", "[BonMember(2)] public int? Y;")]
    [InlineData("[BonMember(2)] public int Y;", "[BonMember(2)] public int Z;")]
    [InlineData("[BonMember(2)] public int Y;", "[BonMember(3)] public int Y;")]
    public void EditUpdatesTheGeneratedCode(string before, string after)
    {
        var (oldCode, newCode) = (GetCode(before), GetCode(after));

        var expected = GeneratorRunner.Run(newCode).GeneratedSources["Context.g.cs"];
        var actual = GeneratorRunner.RunAfterEdit(oldCode, newCode);

        Assert.Equal(expected, actual);
        Assert.NotEqual(expected, GeneratorRunner.Run(oldCode).GeneratedSources["Context.g.cs"]);
    }

    private static string GetCode(string member) =>
        $$"""[BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } {{member}} } {{Context}}""";
}
