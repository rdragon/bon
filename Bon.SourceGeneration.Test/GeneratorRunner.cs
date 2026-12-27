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

    private const string Usings = "using Bon.Serializer;\nusing System;\nusing System.Collections.Generic;\n";
    private const string Header = Usings + "namespace TestNamespace;\n";

    /// <summary>
    /// Runs the generator on the provided code.
    /// The code is placed in a namespace and has access to the namespaces of Bon, System and System.Collections.Generic.
    /// </summary>
    /// <param name="libraryCode">Optional code of another project that is referenced by the code.</param>
    /// <param name="inGlobalNamespace">Whether to place the code in the global namespace instead.</param>
    public static GeneratorResult Run(string code, string? libraryCode = null, bool inGlobalNamespace = false)
    {
        var references = libraryCode is null ? References.Value : [.. References.Value, CompileLibrary(libraryCode)];
        // The compiler only reports missing XML comments if the documentation mode is Diagnose.
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Diagnose);
        var syntaxTree = CSharpSyntaxTree.ParseText((inGlobalNamespace ? Usings : Header) + code, parseOptions);
        var compilation = CSharpCompilation.Create(
            "GeneratorInput",
            [syntaxTree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        // Make sure that the input itself is valid, so that all errors found in the output are caused by the generator.
        var inputErrors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        if (inputErrors.Length > 0)
        {
            throw new InvalidOperationException(
                "The test input does not compile:" + Environment.NewLine + string.Join(Environment.NewLine, inputErrors.Select(e => e.ToString())));
        }

        GeneratorDriver driver = CSharpGeneratorDriver.Create([CreateGenerator().AsSourceGenerator()], parseOptions: parseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);

        // Run the generator again after an unrelated change. This compares the new definitions to the cached ones.
        driver = driver.RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Unrelated;", parseOptions)));

        var diagnostics = outputCompilation.GetDiagnostics();

        return new GeneratorResult(
            generatorDiagnostics,
            driver.GetRunResult().GeneratedTrees.ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString()),
            diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray(),
            diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Location.SourceTree != syntaxTree).ToArray());
    }

    /// <summary>
    /// Runs the generator on the old code, and then runs the same generator on the new code.
    /// Returns the single file that was generated for the new code.
    /// </summary>
    public static string RunAfterEdit(string oldCode, string newCode)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var oldTree = CSharpSyntaxTree.ParseText(Header + oldCode, parseOptions);
        var newTree = CSharpSyntaxTree.ParseText(Header + newCode, parseOptions);
        var compilation = CSharpCompilation.Create(
            "GeneratorInput",
            [oldTree],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var driver = CSharpGeneratorDriver.Create(CreateGenerator())
            .RunGenerators(compilation)
            .RunGenerators(compilation.ReplaceSyntaxTree(oldTree, newTree));

        return Assert.Single(driver.GetRunResult().GeneratedTrees).ToString();
    }

    /// <summary>
    /// Can be added to the code of a library to give the code that is passed to the generator access to its internal members.
    /// </summary>
    public const string InternalsVisible = "// InternalsVisible\n";

    private static MetadataReference CompileLibrary(string code)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var syntaxTrees = new List<SyntaxTree> { CSharpSyntaxTree.ParseText(Header + code, parseOptions) };

        if (code.Contains(InternalsVisible))
        {
            // An assembly attribute has to be placed before the namespace, so it gets its own file.
            syntaxTrees.Add(CSharpSyntaxTree.ParseText(
                "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"GeneratorInput\")]",
                parseOptions));
        }

        var compilation = CSharpCompilation.Create(
            "Library",
            syntaxTrees,
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                "The library does not compile:" + Environment.NewLine + string.Join(Environment.NewLine, result.Diagnostics));
        }

        return MetadataReference.CreateFromImage(stream.ToArray());
    }
}

/// <param name="Diagnostics">The diagnostics reported by the generator.</param>
/// <param name="GeneratedSources">The generated source files by file name.</param>
/// <param name="CompilationErrors">The compiler errors of the input together with the generated code.</param>
/// <param name="Warnings">The compiler warnings in the generated code.</param>
internal sealed record GeneratorResult(
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyDictionary<string, string> GeneratedSources,
    IReadOnlyList<Diagnostic> CompilationErrors,
    IReadOnlyList<Diagnostic> Warnings)
{
    public IEnumerable<string> ErrorIds => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Id);
}
