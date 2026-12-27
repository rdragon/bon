using Bon.SourceGeneration.Definitions;
using Bon.SourceGeneration.Definitions.Factories;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

namespace Bon.SourceGeneration.CodeGenerators
{
    [Generator]
    internal sealed class SourceGenerator : IIncrementalGenerator
    {
        private readonly DefinitionFactory _factory = new DefinitionFactory();

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var maybeDefinitions = context.SyntaxProvider.ForAttributeWithMetadataName(
                "Bon.Serializer.BonObjectAttribute",
                (_, _1) => true,
                TransformBonObject).Where(maybe => maybe != null);

            var maybeContextClasses = context.SyntaxProvider.ForAttributeWithMetadataName(
                "Bon.Serializer.BonSerializerContextAttribute",
                (_, _1) => true,
                TransformBonSerializerContext);

            var maybeIncludedDefinitions = context.SyntaxProvider.ForAttributeWithMetadataName(
                "Bon.Serializer.BonSerializerContextAttribute",
                (_, _1) => true,
                TransformBonIncludeTypes).SelectMany((maybes, _) => maybes);

            var definitions = maybeDefinitions
                .Where(maybe => maybe.HasData)
                .Select((maybe, _) => maybe.Data)
                .Collect();

            var includedDefinitions = maybeIncludedDefinitions
                .Where(maybe => maybe.HasData)
                .Select((maybe, _) => maybe.Data)
                .Collect();

            var contextClasses = maybeContextClasses.Where(maybe => maybe.HasData).Select((maybe, _) => maybe.Data);
            var maybeOutputs = contextClasses.Combine(definitions.Combine(includedDefinitions)).Select(TryGetOutput);
            var outputs = maybeOutputs.Where(maybe => maybe.HasData).Select((maybe, _) => maybe.Data);

            var diagnostics1 = maybeDefinitions.Where(maybe => !maybe.HasData).Select((maybe, _) => maybe.Diagnostic);
            var diagnostics2 = maybeContextClasses.Where(maybe => !maybe.HasData).Select((maybe, _) => maybe.Diagnostic);
            var diagnostics3 = maybeOutputs.Where(maybe => !maybe.HasData).Select((maybe, _) => maybe.Diagnostic);
            var diagnostics4 = maybeIncludedDefinitions.Where(maybe => !maybe.HasData).Select((maybe, _) => maybe.Diagnostic);

            context.RegisterImplementationSourceOutput(outputs, WriteFile);
            context.RegisterImplementationSourceOutput(diagnostics1, ReportDiagnostic);
            context.RegisterImplementationSourceOutput(diagnostics2, ReportDiagnostic);
            context.RegisterImplementationSourceOutput(diagnostics3, ReportDiagnostic);
            context.RegisterImplementationSourceOutput(diagnostics4, ReportDiagnostic);
        }

        /// <summary>
        /// Returns the definition of the type, or null if the type has type parameters.
        /// No code can be generated for a type with type parameters. The closed forms of the type, such as Node&lt;int&gt;, are found
        /// via the types that refer to them.
        /// </summary>
        private Maybe<IDefinition> TransformBonObject(GeneratorAttributeSyntaxContext context, CancellationToken _)
        {
            var maybe = TryExecute((symbol, sourceGenerator) =>
            {
                DefinitionFactory.RequireAccessibleType(symbol);

                // This is also true for a non-generic type inside a generic type.
                if (symbol.IsGenericType)
                {
                    return null;
                }

                sourceGenerator._factory.Start(context.SemanticModel.Compilation);

                return sourceGenerator._factory.GetDefinition(symbol);
            }, (INamedTypeSymbol)context.TargetSymbol);

            return maybe.HasData && maybe.Data is null ? null : maybe;
        }

        /// <summary>
        /// Returns the definitions of the types in the BonIncludeType attributes of the context class.
        /// </summary>
        private ImmutableArray<Maybe<IDefinition>> TransformBonIncludeTypes(GeneratorAttributeSyntaxContext context, CancellationToken _)
        {
            var contextSymbol = context.TargetSymbol;

            // Constants of another kind are null or belong to code that does not compile.
            return contextSymbol.GetAttributes()
                .Where(attribute => attribute.AttributeClass?.Name == "BonIncludeTypeAttribute")
                .SelectMany(attribute => attribute.ConstructorArguments)
                .Where(argument => argument.Kind == TypedConstantKind.Type)
                .Select(argument => argument.Value)
                .OfType<ITypeSymbol>()
                .Where(type => type.TypeKind != TypeKind.Error)
                .Select(type => GetIncludedDefinition(type, contextSymbol, context.SemanticModel.Compilation))
                .ToImmutableArray();
        }

        private Maybe<IDefinition> GetIncludedDefinition(ITypeSymbol type, ISymbol contextSymbol, Compilation compilation)
        {
            return TryExecute((symbol, sourceGenerator) =>
            {
                if ((symbol as INamedTypeSymbol)?.IsUnboundGenericType == true)
                {
                    throw new SourceGenerationException(
                        $"The type '{symbol}' in the BonIncludeType attribute must have type arguments.",
                        7305,
                        contextSymbol);
                }

                sourceGenerator._factory.Start(compilation);

                return sourceGenerator._factory.GetDefinition(symbol);
            }, type);
        }

        private Maybe<ContextClass> TransformBonSerializerContext(GeneratorAttributeSyntaxContext context, CancellationToken _)
        {
            var isPartialClass = ((TypeDeclarationSyntax)context.TargetNode).Modifiers.Any(SyntaxKind.PartialKeyword);

            if (!isPartialClass)
            {
                return new Maybe<ContextClass>(DiagnosticHelper.GetError(
                    9622,
                    $"The class '{context.TargetSymbol}' must be a partial class.",
                    context.TargetSymbol));
            }

            if (context.TargetSymbol.ContainingType != null || ((INamedTypeSymbol)context.TargetSymbol).IsGenericType)
            {
                return new Maybe<ContextClass>(DiagnosticHelper.GetError(
                    7436,
                    $"The class '{context.TargetSymbol}' cannot be nested in another type or have type parameters.",
                    context.TargetSymbol));
            }

            string debugOutputDirectory = null;

            var attributes = context.TargetSymbol.GetAttributes();
            foreach (var attribute in attributes)
            {
                var name = attribute.AttributeClass?.Name;

                if (name == "BonDebugOutputAttribute")
                {
                    debugOutputDirectory = (string)attribute.ConstructorArguments[0].Value;
                }
            }

            return TryExecute((symbol, _1) =>
            {
                var namespaceName = symbol.ContainingNamespace.IsGlobalNamespace ? null : symbol.ContainingNamespace.ToString();

                return new ContextClass(namespaceName, symbol.Name, symbol.IsRecord, debugOutputDirectory);
            }, (INamedTypeSymbol)context.TargetSymbol);
        }

        private Maybe<CodeGeneratorOutput> TryGetOutput(
            (ContextClass ContextClass, (ImmutableArray<IDefinition> Found, ImmutableArray<IDefinition> Included) Definitions) tuple,
            CancellationToken _)
        {
            return TryExecute((data, _1) =>
            {
                return CodeGeneration.GetCode(data.Definitions.Found.Concat(data.Definitions.Included), data.ContextClass);
            }, tuple);
        }

        private static void WriteFile(SourceProductionContext context, CodeGeneratorOutput output)
        {
            var fileName = $"{output.ClassName}.g.cs";
            DebugOutput.WriteAllText(output.Code, fileName, output.DebugOutputDirectory);
            context.AddSource(fileName, output.Code);
        }

        private static void ReportDiagnostic(SourceProductionContext context, Diagnostic diagnostic)
        {
            context.ReportDiagnostic(diagnostic);
        }

        private Maybe<TOut> TryExecute<TIn, TOut>(Func<TIn, SourceGenerator, TOut> func, TIn parameter)
        {
            try
            {
                return new Maybe<TOut>(func(parameter, this));
            }
            catch (Exception ex)
            {
                DebugOutput.WriteException(ex);

                return new Maybe<TOut>(GetDiagnostic(ex));
            }
        }

        private static Diagnostic GetDiagnostic(Exception exception)
        {
            if ((exception as SourceGenerationException)?.Diagnostic is Diagnostic diagnostic)
            {
                return diagnostic;
            }

            return DiagnosticHelper.GetError(9999, exception.ToString(), null);
        }
    }
}
