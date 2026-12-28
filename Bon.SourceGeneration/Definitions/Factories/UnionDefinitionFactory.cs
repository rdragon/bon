using Bon.SourceGeneration.Definitions;
using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.Definitions.Factories
{
    internal sealed class UnionDefinitionFactory
    {
        private readonly DefinitionFactory _definitionFactory;

        public UnionDefinitionFactory(DefinitionFactory definitionFactory)
        {
            _definitionFactory = definitionFactory;
        }

        public IDefinition TryGetUnionDefinition(SymbolInfo symbolInfo)
        {
            var symbol = symbolInfo.GetNamedTypeSymbol();

            if (!(symbol.TypeKind == TypeKind.Interface || symbol.TypeKind == TypeKind.Class && symbol.IsAbstract))
            {
                ForbidBonDerivedType(symbol);

                return null;
            }

            DefinitionFactory.RequireAccessibleType(symbol);

            var members = new List<UnionMember>();
            var unionDefinition = new UnionDefinition(symbolInfo.Type, members);

            // The members are added to the list below. They can refer to the union.
            _definitionFactory.Add(unionDefinition);

            foreach (var attribute in GetBonDerivedTypeAttributes(symbol).OrderBy(attribute => attribute.MemberId))
            {
                var definition = _definitionFactory.GetDefinition(attribute.Symbol);

                if (definition.IsNullable)
                {
                    definition = ((IGeneratedOnlyDefinition)definition).SwapNullability();
                }

                members.Add(new UnionMember(attribute.MemberId, definition));
            }

            if (members.Count == 0)
            {
                throw new SourceGenerationException(
                    $"The {GetName(symbol)} must have at least one BonDerivedType attribute.",
                    8876,
                    symbol);
            }

            RequireUniqueIds(members, symbol);
            RequireUniqueTypes(members, symbol);

            return unionDefinition;
        }

        /// <summary>
        /// Without this check the attribute would have no effect, and a value of the listed type would silently lose its own members.
        /// </summary>
        private static void ForbidBonDerivedType(ITypeSymbol symbol)
        {
            if (symbol.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "BonDerivedTypeAttribute"))
            {
                throw new SourceGenerationException(
                    $"The BonDerivedType attribute can only be used on interfaces and abstract classes. Error in type '{symbol}'.",
                    4052,
                    symbol);
            }
        }

        private static void RequireUniqueIds(IReadOnlyList<UnionMember> members, ITypeSymbol symbol)
        {
            for (int i = 0; i < members.Count - 1; i++)
            {
                if (members[i].Id == members[i + 1].Id)
                {
                    throw new SourceGenerationException(
                        $"Multiple members with ID {members[i].Id} for {GetName(symbol)} found.",
                        8958,
                        symbol);
                }
            }
        }

        private static void RequireUniqueTypes(IReadOnlyList<UnionMember> members, ITypeSymbol symbol)
        {
            var types = new HashSet<string>();

            if (members.Select(member => member.Definition.Type).Where(type => !types.Add(type)).TryGetFirst(out var duplicateType))
            {
                throw new SourceGenerationException(
                    $"Multiple IDs for type '{duplicateType.Replace("global::", "")}' of {GetName(symbol)} found.",
                    3183,
                    symbol);
            }
        }

        private IEnumerable<BonDerivedTypeAttribute> GetBonDerivedTypeAttributes(INamedTypeSymbol symbol)
        {
            foreach (var attribute in symbol.GetAttributes())
            {
                var name = attribute.AttributeClass?.Name;

                if (name == "BonDerivedTypeAttribute")
                {
                    var memberId = (int)attribute.ConstructorArguments[0].Value;
                    var type = (ITypeSymbol)attribute.ConstructorArguments[1].Value;

                    if (memberId < 0)
                    {
                        // Negative member IDs result in larger message sizes.
                        throw new SourceGenerationException(
                            $"Type '{symbol}' has a BonDerivedType attribute with a negative ID. This is not supported.",
                            8275,
                            symbol);
                    }

                    if (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct ||
                        type.IsAbstract ||
                        !_definitionFactory.IsAssignableTo(type, symbol))
                    {
                        throw new SourceGenerationException(
                            $"The type '{type}' must be a non-abstract class or struct implementing '{symbol}'.",
                            3974,
                            symbol);
                    }

                    yield return new BonDerivedTypeAttribute(memberId, type);
                }
            }
        }

        private sealed class BonDerivedTypeAttribute
        {
            public int MemberId { get; }
            public ITypeSymbol Symbol { get; }

            public BonDerivedTypeAttribute(int memberId, ITypeSymbol symbol)
            {
                MemberId = memberId;
                Symbol = symbol;
            }
        }

        private static string GetName(ITypeSymbol symbol)
        {
            return $"{GetKindName(symbol)} '{symbol}'";
        }

        private static string GetKindName(ITypeSymbol symbol)
        {
            return symbol.TypeKind == TypeKind.Interface ? "interface" : "abstract class";
        }
    }
}
