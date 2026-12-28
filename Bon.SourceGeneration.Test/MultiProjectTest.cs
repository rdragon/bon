namespace Bon.SourceGeneration.Test;

public sealed class MultiProjectTest : DiagnosticTestBase
{
    private const string Library = """
        [BonObject] public sealed class Used { [BonMember(1)] public int X { get; set; } }
        [BonObject] public sealed class Unused { [BonMember(1)] public int Y { get; set; } }
        """;

    [Fact]
    public void ReferencedTypeOfOtherProjectIsIncluded()
    {
        var result = RequireSuccess("[BonObject] public sealed class A { [BonMember(1)] public Used? Used { get; set; } }", Library);

        Assert.Contains("TestNamespace.Used", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void UnreferencedTypeOfOtherProjectIsNotIncluded()
    {
        var result = RequireSuccess("[BonObject] public sealed class A { [BonMember(1)] public Used? Used { get; set; } }", Library);

        Assert.DoesNotContain("TestNamespace.Unused", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void IncludedTypeOfUnionOfOtherProjectIsIncluded()
    {
        var result = RequireSuccess(
            "[BonObject] public sealed class A { [BonMember(1)] public IShape? Shape { get; set; } }",
            """
            [BonDerivedType(1, typeof(Circle))] public interface IShape;
            [BonObject] public sealed class Circle : IShape { [BonMember(1)] public int Radius { get; set; } }
            """);

        Assert.Contains("TestNamespace.Circle", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }
}
