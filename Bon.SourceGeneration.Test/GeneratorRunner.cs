using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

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
    /// <param name="inIde">
    /// Whether to reference the other project like an IDE does. The generator then has access to the source code of that project.
    /// </param>
    public static GeneratorResult Run(string code, string? libraryCode = null, bool inGlobalNamespace = false, bool inIde = false)
    {
        var references = libraryCode is null ? References.Value : [.. References.Value, GetLibraryReference(libraryCode, inIde)];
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

        var diagnostics = outputCompilation.GetDiagnostics();

        return new GeneratorResult(
            generatorDiagnostics,
            driver.GetRunResult().GeneratedTrees.ToDictionary(tree => Path.GetFileName(tree.FilePath), tree => tree.ToString()),
            diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray(),
            diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Location.SourceTree != syntaxTree).ToArray(),
            outputCompilation);
    }

    /// <summary>
    /// Runs the generator on the provided code, and loads the resulting assembly together with the assembly of the library.
    /// </summary>
    public static Assembly Load(string code, string libraryCode)
    {
        var result = Run(code, libraryCode);
        Assert.Empty(result.Diagnostics);

        var loadContext = new AssemblyLoadContext(null, isCollectible: true);
        var library = loadContext.LoadFromStream(new MemoryStream(Emit(CompileLibrary(libraryCode))));
        loadContext.Resolving += (_, name) => name.Name == library.GetName().Name ? library : null;

        return loadContext.LoadFromStream(new MemoryStream(Emit(result.OutputCompilation)));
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
    /// Runs the generator on the code, and then runs the same generator again after an unrelated edit.
    /// Returns for each output of the second run whether it is new or the same as in the first run.
    /// </summary>
    public static IReadOnlyList<IncrementalStepRunReason> GetOutputReasonsAfterUnrelatedEdit(string code)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var compilation = CSharpCompilation.Create(
            "GeneratorInput",
            [CSharpSyntaxTree.ParseText(Header + code, parseOptions)],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var driver = CSharpGeneratorDriver.Create(
                [CreateGenerator().AsSourceGenerator()],
                parseOptions: parseOptions,
                driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true))
            .RunGenerators(compilation)
            .RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Unrelated;", parseOptions)));

        return Assert.Single(driver.GetRunResult().Results).TrackedOutputSteps
            .SelectMany(pair => pair.Value)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToArray();
    }

    /// <summary>
    /// Runs the same generator on all the code samples at the same time. Returns the code that was generated for each of them.
    /// </summary>
    public static string[] RunInParallel(IReadOnlyList<string> codes)
    {
        var generator = CreateGenerator();
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);

        return codes.AsParallel().AsOrdered().WithDegreeOfParallelism(8)
            .Select(code => CSharpCompilation.Create(
                "GeneratorInput",
                [CSharpSyntaxTree.ParseText(Header + code, parseOptions)],
                References.Value,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)))
            .Select(compilation => CSharpGeneratorDriver.Create(generator).RunGenerators(compilation).GetRunResult())
            .Select(result => Assert.Single(result.GeneratedTrees).ToString())
            .ToArray();
    }

    /// <summary>
    /// Can be added to the code of a library to give the code that is passed to the generator access to its internal members.
    /// </summary>
    public const string InternalsVisible = "// InternalsVisible\n";

    /// <summary>
    /// Can be added to the code of a library to give it access to the attribute [Missing] and the class MissingClass.
    /// The assembly that declares them is not available at run time.
    /// </summary>
    public const string MissingAssembly = "// MissingAssembly\n";

    /// <summary>
    /// Returns the reference to use when compiling code that uses the library.
    /// Just like in a normal build this is a reference assembly, which does not contain the members that the code has no access to.
    /// </summary>
    /// <param name="inIde">See <see cref="Run"/>.</param>
    private static MetadataReference GetLibraryReference(string code, bool inIde)
    {
        var compilation = CompileLibrary(code);

        return inIde ?
            compilation.ToMetadataReference() :
            MetadataReference.CreateFromImage(Emit(compilation, new EmitOptions(metadataOnly: true, includePrivateMembers: false)));
    }

    private static CSharpCompilation CompileLibrary(string code)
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

        IReadOnlyList<MetadataReference> references = References.Value;

        if (code.Contains(MissingAssembly))
        {
            references = [.. references, CompileMissingAssembly()];
        }

        return CSharpCompilation.Create(
            "Library",
            syntaxTrees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static MetadataReference CompileMissingAssembly()
    {
        var compilation = CSharpCompilation.Create(
            "Missing",
            [CSharpSyntaxTree.ParseText("public sealed class MissingAttribute : System.Attribute { } public class MissingClass { }")],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return MetadataReference.CreateFromImage(Emit(compilation));
    }

    private static byte[] Emit(Compilation compilation, EmitOptions? options = null)
    {
        var stream = new MemoryStream();
        var result = compilation.Emit(stream, options: options);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                "The code does not compile:" + Environment.NewLine + string.Join(Environment.NewLine, result.Diagnostics));
        }

        return stream.ToArray();
    }
}

/// <param name="Diagnostics">The diagnostics reported by the generator.</param>
/// <param name="GeneratedSources">The generated source files by file name.</param>
/// <param name="CompilationErrors">The compiler errors of the input together with the generated code.</param>
/// <param name="Warnings">The compiler warnings in the generated code.</param>
/// <param name="OutputCompilation">The input together with the generated code.</param>
internal sealed record GeneratorResult(
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyDictionary<string, string> GeneratedSources,
    IReadOnlyList<Diagnostic> CompilationErrors,
    IReadOnlyList<Diagnostic> Warnings,
    Compilation OutputCompilation)
{
    public IEnumerable<string> ErrorIds => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Id);
}
