using Microsoft.CodeAnalysis;

namespace Bon.SourceGeneration.Test;

public abstract class DiagnosticTestBase
{
    /// <summary>
    /// A context class that is added to the test input so that the generator has something to generate code for.
    /// </summary>
    protected const string Context = "[BonSerializerContext] public partial class Context : IBonSerializerContext { }";

    /// <summary>
    /// Requires that the generator reports exactly one error, that this error has the provided ID and that its message contains
    /// the provided text.
    /// </summary>
    internal static Diagnostic RequireError(int number, string code, string messageContains, string? libraryCode = null)
    {
        var result = GeneratorRunner.Run(code + "\n" + Context, libraryCode);
        var expectedId = $"BON{number:0000}";

        var diagnostic = Assert.Single(result.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(expectedId, diagnostic.Id);
        Assert.Contains(messageContains, diagnostic.GetMessage());

        return diagnostic;
    }

    /// <summary>
    /// Requires that the generator succeeds without any diagnostics and that the generated code compiles.
    /// </summary>
    internal static GeneratorResult RequireSuccess(string code, string? libraryCode = null)
    {
        var result = GeneratorRunner.Run(code + "\n" + Context, libraryCode);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.CompilationErrors);
        Assert.Contains("TestNamespace.Context.g.cs", result.GeneratedSources.Keys);

        return result;
    }
}
