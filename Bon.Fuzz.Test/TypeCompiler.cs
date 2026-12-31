using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Bon.Fuzz.Test;

/// <summary>
/// Compiles the code of <see cref="RandomTypes"/> together with the code that the source generator creates for it.
/// </summary>
internal static class TypeCompiler
{
    private const string GeneratorTypeName = "Bon.SourceGeneration.CodeGenerators.SourceGenerator";

    private static readonly Lazy<MetadataReference[]> References = new(() =>
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))]);

    public static RandomAssembly Compile(string code)
    {
        // The generator is internal, so it is instantiated by reflection.
        var generatorType = Assembly.Load("Bon.SourceGeneration").GetType(GeneratorTypeName, throwOnError: true)!;
        var generator = (IIncrementalGenerator)Activator.CreateInstance(generatorType, nonPublic: true)!;

        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var compilation = CSharpCompilation.Create(
            "RandomTypes",
            [CSharpSyntaxTree.ParseText(code, parseOptions)],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release));

        CSharpGeneratorDriver.Create([generator.AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);

        var stream = new MemoryStream();
        var result = outputCompilation.Emit(stream);

        if (!result.Success || !generatorDiagnostics.IsEmpty)
        {
            // Those of the generator come first, because the code that it did not create causes the other errors.
            var errors = generatorDiagnostics
                .Concat(result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
                .Take(10);
            throw new InvalidOperationException($"The random types do not compile:\n{string.Join('\n', errors)}");
        }

        stream.Position = 0;

        return new RandomAssembly(new AssemblyLoadContext(null, isCollectible: true).LoadFromStream(stream));
    }
}

internal sealed class RandomAssembly(Assembly assembly)
{
    public IReadOnlyList<TypePair> Pairs { get; } = (TypePair[])assembly.GetType("Main.Pairs")!.GetField("All")!.GetValue(null)!;

    public IBonSerializerContext CreateContext() => (IBonSerializerContext)Activator.CreateInstance(assembly.GetType("Main.Context")!)!;
}
