using Microsoft.CodeAnalysis;

namespace Bon.SourceGeneration.Test;

/// <summary>
/// An IDE runs the generator again after every edit. The output must then be the same as when the
/// generator runs on the new code for the first time.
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
    [InlineData("[BonMember(2)] public int Y { get; set; }", "[BonMember(2)] public int Y { get; init; }")]
    [InlineData("public A(int x, int y = 1) { } [BonMember(2)] public int Y;", "public A(int x, int y = 2) { } [BonMember(2)] public int Y;")]
    [InlineData("public A(int x, int y) { } [BonMember(2)] public required int Y;", "public A(int x, in int y) { } [BonMember(2)] public required int Y;")]
    [InlineData("[BonMember(2)] public required int Y;", "public A() { } [BonMember(2)] public required int Y;", "struct")]
    public void EditUpdatesTheGeneratedCode(string before, string after, string kind = "sealed class")
    {
        var (oldCode, newCode) = (GetCode(before, kind), GetCode(after, kind));

        var expected = GeneratorRunner.Run(newCode).GeneratedSources["TestNamespace.Context.g.cs"];
        var actual = GeneratorRunner.RunAfterEdit(oldCode, newCode);

        Assert.Equal(expected, actual);
        Assert.NotEqual(expected, GeneratorRunner.Run(oldCode).GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    /// <summary>
    /// A nullable int and a nullable long have the same schema type, but not the same generated code.
    /// </summary>
    [Fact]
    public void ChangeOfUnderlyingTypeOfEnumUpdatesTheGeneratedCode()
    {
        var oldCode = "public enum E { X }" + GetCode("[BonMember(2)] public E? Y { get; set; }", "sealed class");
        var newCode = oldCode.Replace("enum E", "enum E : long");

        var expected = GeneratorRunner.Run(newCode).GeneratedSources["TestNamespace.Context.g.cs"];

        Assert.Equal(expected, GeneratorRunner.RunAfterEdit(oldCode, newCode));
        Assert.NotEqual(expected, GeneratorRunner.Run(oldCode).GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    /// <summary>
    /// The code is generated again after every edit, but an unchanged file must not be added to the compilation again.
    /// </summary>
    [Fact]
    public void UnrelatedEditDoesNotAddTheGeneratedCodeAgain()
    {
        var reasons = GeneratorRunner.GetOutputReasonsAfterUnrelatedEdit(GetCode("[BonMember(2)] public A? Y { get; set; }", "sealed class"));

        Assert.NotEmpty(reasons);
        Assert.All(reasons, reason => Assert.Equal(IncrementalStepRunReason.Cached, reason));
    }

    /// <summary>
    /// An IDE can use the same generator for several versions of the code at the same time.
    /// </summary>
    [Fact]
    public void GeneratorCanRunInParallel()
    {
        var codes = Enumerable.Range(2, 100).Select(id => GetCode($"[BonMember({id})] public B? Y; ", "sealed class") +
            "[BonObject] public sealed class B { [BonMember(1)] public A? Z { get; set; } }").ToArray();

        var expected = codes.Select(code => GeneratorRunner.Run(code).GeneratedSources["TestNamespace.Context.g.cs"]);

        Assert.Equal(expected, GeneratorRunner.RunInParallel(codes));
    }

    private static string GetCode(string member, string kind) =>
        $$"""[BonObject] public {{kind}} A { [BonMember(1)] public int X { get; set; } {{member}} } {{Context}}""";
}
