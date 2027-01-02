namespace Bon.SourceGeneration.Test;

public sealed class ContextDiagnosticTest : DiagnosticTestBase
{
    [Fact]
    public void ContextThatIsNotPartialIsRejected()
    {
        var result = GeneratorRunner.Run("[BonSerializerContext] public class Context : IBonSerializerContext { }");

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("BON9622", diagnostic.Id);
        Assert.Contains("The class 'TestNamespace.Context' must be a partial class.", diagnostic.GetMessage());
        Assert.Empty(result.GeneratedSources);
    }

    [Theory]
    [InlineData("partial record Context")]
    [InlineData("partial record class Context")]
    public void ContextCanBeRecord(string declaration)
    {
        var result = GeneratorRunner.Run($"[BonSerializerContext] public {declaration} : IBonSerializerContext;");

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.CompilationErrors);
        Assert.Contains("partial record Context", Assert.Single(result.GeneratedSources).Value);
    }

    [Fact]
    public void RecordContextThatIsNotPartialIsRejected()
    {
        var result = GeneratorRunner.Run("[BonSerializerContext] public record Context : IBonSerializerContext;");

        Assert.Equal("BON9622", Assert.Single(result.Diagnostics).Id);
    }

    [Theory]
    [InlineData("public partial class Outer { [BonSerializerContext] public partial class Context : IBonSerializerContext { } }")]
    [InlineData("[BonSerializerContext] public partial class Context<T> : IBonSerializerContext { }")]
    public void NestedOrGenericContextIsRejected(string code)
    {
        var result = GeneratorRunner.Run(code);

        Assert.Equal("BON7436", Assert.Single(result.Diagnostics).Id);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void ContextGeneratesCodeInItsNamespace()
    {
        var result = RequireSuccess("[BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } }");

        var code = Assert.Single(result.GeneratedSources).Value;
        Assert.Contains("namespace TestNamespace", code);
        Assert.Contains("partial class Context", code);
    }

    [Fact]
    public void ContextsInDifferentNamespacesCanHaveTheSameName()
    {
        var result = GeneratorRunner.Run("""
            [BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } }

            namespace First { [BonSerializerContext] public partial class Context : IBonSerializerContext { } }
            namespace Second.@event { [BonSerializerContext] public partial class Context : IBonSerializerContext { } }
            """, inGlobalNamespace: true);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.CompilationErrors);
        Assert.Equal(["First.Context.g.cs", "Second.event.Context.g.cs"], result.GeneratedSources.Keys.Order());
    }

    [Fact]
    public void ContextCanBeNamedAfterKeyword()
    {
        var result = GeneratorRunner.Run("[BonSerializerContext] public partial class @class : IBonSerializerContext { }");

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.CompilationErrors);
        Assert.Equal("TestNamespace.class.g.cs", Assert.Single(result.GeneratedSources).Key);
    }

    [Fact]
    public void ContextCanBeInGlobalNamespace()
    {
        var result = GeneratorRunner.Run("""
            [BonObject] public enum E { X }
            [BonObject] [BonDerivedType(1, typeof(S))] public interface I { }
            [BonObject] public struct S : I { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class G<T> { [BonMember(1)] public T X { get; set; } = default!; }
            [BonObject] public sealed class A
            {
                [BonMember(1)] public E? M1 { get; set; }
                [BonMember(2)] public I? M2 { get; set; }
                [BonMember(3)] public Dictionary<Guid, List<S?>>? M3 { get; set; }
                [BonMember(4)] public G<A>? M4 { get; set; }
            }
            """ + "\n" + Context, inGlobalNamespace: true);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.CompilationErrors);
        Assert.Empty(result.Warnings);
        Assert.Contains("partial class Context", Assert.Single(result.GeneratedSources).Value);
    }

    [Fact]
    public void ObjectsWithoutContextGenerateNothing()
    {
        var result = GeneratorRunner.Run("[BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } }");

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void EachErrorIsReportedOnce()
    {
        var result = GeneratorRunner.Run("""
            [BonObject] public sealed class A { [BonMember(-1)] public int X { get; set; } }
            [BonObject] public interface IB { }
            [BonSerializerContext] public class Context : IBonSerializerContext { }
            """);

        Assert.Equal(["BON5347", "BON8876", "BON9622"], result.Diagnostics.Select(d => d.Id).Order());
    }

    [Fact]
    public void DiagnosticPointsToTheOffendingSymbol()
    {
        var result = GeneratorRunner.Run("""
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
                [BonMember(-1)] public int Negative { get; set; }
            }
            """ + "\n" + Context);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.NotNull(diagnostic.Location.SourceTree);
        Assert.Contains("Negative", diagnostic.Location.SourceTree.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }
}
