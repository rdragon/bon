using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Bon.SourceGeneration.Test;

/// <summary>
/// Runs the Bon source generator on a piece of source code.
/// </summary>
internal static class GeneratorRunner
{
    private const string GeneratorTypeName = "Bon.SourceGeneration.CodeGenerators.SourceGenerator";

    private static readonly Lazy<IReadOnlyList<MetadataReference>> References = new(LoadReferences);

    /// <summary>
    /// The generator is internal, so it is instantiated by reflection.
    /// </summary>
    private static IIncrementalGenerator CreateGenerator()
    {
        var type = Assembly.Load("Bon.SourceGeneration").GetType(GeneratorTypeName, throwOnError: true)!;

        return (IIncrementalGenerator)Activator.CreateInstance(type, nonPublic: true)!;
    }

    private static IReadOnlyList<MetadataReference> LoadReferences()
    {
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);

        // This includes Bon.Serializer.dll, because this test project references it.
        return paths.Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToArray();
    }

    private const string Header = "using Bon.Serializer;\nusing System;\nusing System.Collections.Generic;\nnamespace TestNamespace;\n";

    /// <summary>
    /// Runs the generator on the provided code.
    /// The code is placed in a namespace and has access to the namespaces of Bon, System and System.Collections.Generic.
    /// </summary>
    public static GeneratorResult Run(string code)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(Header + code, new CSharpParseOptions(LanguageVersion.Latest));
        var compilation = CSharpCompilation.Create(
            "GeneratorInput",
            [syntaxTree],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        // Make sure that the input itself is valid, so that all errors found in the output are caused by the generator.
        var inputErrors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        if (inputErrors.Length > 0)
        {
            throw new InvalidOperationException(
                "The test input does not compile:" + Environment.NewLine + string.Join(Environment.NewLine, inputErrors.Select(e => e.ToString())));
        }

        GeneratorDriver driver = CSharpGeneratorDriver.Create(CreateGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);

        return new GeneratorResult(
            generatorDiagnostics,
            driver.GetRunResult().GeneratedTrees.ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString()),
            outputCompilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray());
    }
}

/// <param name="Diagnostics">The diagnostics reported by the generator.</param>
/// <param name="GeneratedSources">The generated source files by file name.</param>
/// <param name="CompilationErrors">The compiler errors of the input together with the generated code.</param>
internal sealed record GeneratorResult(
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyDictionary<string, string> GeneratedSources,
    IReadOnlyList<Diagnostic> CompilationErrors)
{
    public IEnumerable<string> ErrorIds => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Id);
}
