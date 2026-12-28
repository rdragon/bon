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
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var definitions = ReportErrors(context, context.SyntaxProvider.ForAttributeWithMetadataName(
                "Bon.Serializer.BonObjectAttribute",
                (_, _1) => true,
                TransformBonObject)).Where(definition => definition != null);

            var includedDefinitions = ReportErrors(context, context.SyntaxProvider.ForAttributeWithMetadataName(
                "Bon.Serializer.BonSerializerContextAttribute",
                (_, _1) => true,
                TransformBonIncludeTypes).SelectMany((maybes, _) => maybes));

            var contextClasses = ReportErrors(context, context.SyntaxProvider.ForAttributeWithMetadataName(
                "Bon.Serializer.BonSerializerContextAttribute",
                (_, _1) => true,
                TransformBonSerializerContext));

            var outputs = ReportErrors(context, contextClasses
                .Combine(definitions.Collect().Combine(includedDefinitions.Collect()))
                .Select(TryGetOutput));

            context.RegisterImplementationSourceOutput(outputs, WriteFile);
        }

        /// <summary>
        /// Reports the diagnostics of the values without data, and returns the data of the other values.
        /// </summary>
        private static IncrementalValuesProvider<T> ReportErrors<T>(
            IncrementalGeneratorInitializationContext context,
            IncrementalValuesProvider<Maybe<T>> maybes)
        {
            var diagnostics = maybes.Where(maybe => !maybe.HasData).Select((maybe, _) => maybe.Diagnostic).Collect();

            context.RegisterImplementationSourceOutput(diagnostics, (output, items) =>
            {
                // An error in a type is also found via every type that refers to it.
                foreach (var diagnostic in items.Distinct())
                {
                    output.ReportDiagnostic(diagnostic);
                }
            });

            return maybes.Where(maybe => maybe.HasData).Select((maybe, _) => maybe.Data);
        }

        /// <summary>
        /// Returns the definition of the type, or null if the type has type parameters.
        /// No code can be generated for a type with type parameters. The closed forms of the type, such as Node&lt;int&gt;, are found
        /// via the types that refer to them.
        /// </summary>
        private static Maybe<IDefinition> TransformBonObject(GeneratorAttributeSyntaxContext context, CancellationToken _)
        {
            var symbol = (INamedTypeSymbol)context.TargetSymbol;

            return TryExecute(() =>
            {
                DefinitionFactory.RequireAccessibleType(symbol);

                // This is also true for a non-generic type inside a generic type.
                if (symbol.IsGenericType)
                {
                    return null;
                }

                return DefinitionFactory.GetDefinition(symbol, context.SemanticModel.Compilation);
            });
        }

        /// <summary>
        /// Returns the definitions of the types in the BonIncludeType attributes of the context class.
        /// </summary>
        private static ImmutableArray<Maybe<IDefinition>> TransformBonIncludeTypes(GeneratorAttributeSyntaxContext context, CancellationToken _)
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

        private static Maybe<IDefinition> GetIncludedDefinition(ITypeSymbol type, ISymbol contextSymbol, Compilation compilation)
        {
            return TryExecute(() =>
            {
                if ((type as INamedTypeSymbol)?.IsUnboundGenericType == true)
                {
                    throw new SourceGenerationException(
                        $"The type '{type}' in the BonIncludeType attribute must have type arguments.",
                        7305,
                        contextSymbol);
                }

                try
                {
                    return DefinitionFactory.GetDefinition(type, compilation);
                }
                catch (SourceGenerationException ex) when (ex.ShouldMoveTo((ITypeSymbol)contextSymbol, compilation))
                {
                    throw new SourceGenerationException(ex, contextSymbol);
                }
            });
        }

        private static Maybe<ContextClass> TransformBonSerializerContext(GeneratorAttributeSyntaxContext context, CancellationToken _)
        {
            var symbol = (INamedTypeSymbol)context.TargetSymbol;

            return TryExecute(() =>
            {
                if (!((TypeDeclarationSyntax)context.TargetNode).Modifiers.Any(SyntaxKind.PartialKeyword))
                {
                    throw new SourceGenerationException($"The class '{symbol}' must be a partial class.", 9622, symbol);
                }

                if (symbol.ContainingType != null || symbol.IsGenericType)
                {
                    throw new SourceGenerationException(
                        $"The class '{symbol}' cannot be nested in another type or have type parameters.",
                        7436,
                        symbol);
                }

                var namespaceName = symbol.ContainingNamespace.IsGlobalNamespace ? null : symbol.ContainingNamespace.ToString();

                var debugOutputDirectory = symbol.GetAttributes()
                    .Where(attribute => attribute.AttributeClass?.Name == "BonDebugOutputAttribute")
                    .SelectMany(attribute => attribute.ConstructorArguments)
                    .Select(argument => argument.Value)
                    .OfType<string>()
                    .FirstOrDefault();

                return new ContextClass(namespaceName, symbol.Name, symbol.IsRecord, debugOutputDirectory);
            });
        }

        private static Maybe<CodeGeneratorOutput> TryGetOutput(
            (ContextClass ContextClass, (ImmutableArray<IDefinition> Found, ImmutableArray<IDefinition> Included) Definitions) tuple,
            CancellationToken _)
        {
            return TryExecute(() =>
                CodeGeneration.GetCode(tuple.Definitions.Found.Concat(tuple.Definitions.Included), tuple.ContextClass));
        }

        private static void WriteFile(SourceProductionContext context, CodeGeneratorOutput output)
        {
            var fileName = $"{output.ClassName}.g.cs";
            DebugOutput.WriteCode(output.Code, fileName, output.DebugOutputDirectory);
            context.AddSource(fileName, output.Code);
        }

        private static Maybe<T> TryExecute<T>(Func<T> func)
        {
            try
            {
                return new Maybe<T>(func());
            }
            catch (Exception ex)
            {
                DebugOutput.WriteException(ex);

                return new Maybe<T>(GetDiagnostic(ex));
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
