using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.Definitions.Factories
{
    internal sealed class RecordDefinitionFactory
    {
        private readonly DefinitionFactory _definitionFactory;

        public RecordDefinitionFactory(DefinitionFactory definitionFactory)
        {
            _definitionFactory = definitionFactory;
        }

        public RecordDefinition GetRecordDefinitionWithoutMembers(SymbolInfo symbolInfo)
        {
            var symbol = symbolInfo.Symbol;
            var isConcreteType = symbolInfo.TypeArguments.All(arg => !(arg is ITypeParameterSymbol));
            var isValueType = symbol.IsValueType;
            var isNullable = symbolInfo.IsNullable;
            var hasOnDeserialized = HasOnDeserialized(symbolInfo);

            if (!symbol.IsAccessible())
            {
                throw new SourceGenerationException($"Type '{symbol}' should be public or internal.", 1124, symbol);
            }

            return new RecordDefinition(
                symbolInfo.Type,
                Array.Empty<Member>(),
                isValueType,
                false,
                hasOnDeserialized,
                isConcreteType,
                isNullable);
        }

        private static bool HasOnDeserialized(SymbolInfo symbolInfo)
        {
            return GetTypeAndBaseTypes(symbolInfo.Symbol).SelectMany(type => type.GetMembers()).Any(member =>
                member.Kind == SymbolKind.Method &&
                member.Name == "OnDeserialized" &&
                member.IsAccessible() &&
                member is IMethodSymbol method &&
                method.Parameters.Length == 0);
        }

        public void AddMembers(RecordDefinition definition, INamedTypeSymbol symbol)
        {
            if (!definition.IsConcreteType)
            {
                return;
            }

            var bonObjectAttribute = RequireBonObjectAttribute(symbol);
            var members = GetMembers(symbol);
            var hasValidConstructor = SetConstructorIndices(symbol, members, bonObjectAttribute);

            definition.Members = members;
            definition.HasValidConstructor = hasValidConstructor;
        }

        /// <summary>
        /// Returns all the serializable members ordered by ID, including the members inherited from base classes.
        /// </summary>
        private IReadOnlyList<Member> GetMembers(INamedTypeSymbol symbol)
        {
            var members = GetDeclaredAndInheritedMembers(symbol)
                .OrderBy(member => member.Id)
                .ToArray();

            if (members.Length == 0)
            {
                members = new[] { Member.CreateVirtualMember() };
            }

            RequireUniqueIds(members, symbol);
            ForbidReservedIds(members, symbol);

            return members;
        }

        /// <summary>
        /// Returns the serializable members of the type and its base classes.
        /// The base classes do not need a BonObject attribute, as the BonMember attribute on their members is explicit enough.
        /// </summary>
        private IReadOnlyList<Member> GetDeclaredAndInheritedMembers(INamedTypeSymbol symbol)
        {
            var members = new Dictionary<string, Member>();
            var derivedSymbols = new Dictionary<string, ISymbol>();

            foreach (var type in GetTypeAndBaseTypes(symbol))
            {
                var typeMembers = type.GetMembers();

                foreach (var memberSymbol in typeMembers)
                {
                    var name = memberSymbol.Name;
                    var hasDerivedSymbol = derivedSymbols.TryGetValue(name, out var derivedSymbol);
                    var isSerialized = members.TryGetValue(name, out var derivedMember);

                    if (hasDerivedSymbol && derivedSymbol.IsOverride && isSerialized)
                    {
                        // The attribute on the override takes precedence.
                        continue;
                    }

                    if (!(TryGetMember(memberSymbol) is Member member))
                    {
                        continue;
                    }

                    if (hasDerivedSymbol && !derivedSymbol.IsOverride)
                    {
                        // The generated code accesses members by name, so it cannot reach a hidden member.
                        // This is only fine if the hiding member clearly replaces the hidden member.
                        if (isSerialized && derivedMember.Id == member.Id)
                        {
                            continue;
                        }

                        throw new SourceGenerationException(
                            $"Member '{memberSymbol}' cannot be serialized as part of type '{symbol}' because it is hidden by " +
                            $"'{derivedSymbol}'.",
                            4471,
                            derivedSymbol);
                    }

                    members.Add(name, member);
                }

                // Inaccessible members do not hide the members of a base class from the generated code.
                foreach (var memberSymbol in typeMembers.Where(member => member.IsAccessible()))
                {
                    // Keep the most derived symbol, unless it is an override. In that case the overridden symbol is equivalent,
                    // but that one can in turn hide a member.
                    if (!derivedSymbols.TryGetValue(memberSymbol.Name, out var derivedSymbol) || derivedSymbol.IsOverride)
                    {
                        derivedSymbols[memberSymbol.Name] = memberSymbol;
                    }
                }
            }

            return members.Values.ToArray();
        }

        private static IEnumerable<ITypeSymbol> GetTypeAndBaseTypes(ITypeSymbol symbol)
        {
            for (var type = symbol; type != null; type = type.BaseType)
            {
                yield return type;
            }
        }

        private static AttributeData RequireBonObjectAttribute(ISymbol symbol)
        {
            var attributes = symbol.GetAttributes().Where(attribute => attribute.AttributeClass?.Name == "BonObjectAttribute");
            if (attributes.TryGetFirst(out var result))
            {
                return result;
            }

            throw new SourceGenerationException(
                $"Type '{symbol}' must have a BonObjectAttribute.",
                1761,
                symbol);
        }

        private static void RequireUniqueIds(IReadOnlyList<Member> members, ISymbol symbol)
        {
            for (int i = 0; i < members.Count - 1; i++)
            {
                if (members[i].Id == members[i + 1].Id)
                {
                    throw new SourceGenerationException(
                        $"Multiple members with ID {members[i].Id} found in type '{symbol}'.",
                        6948,
                        symbol);
                }
            }
        }

        private static void ForbidReservedIds(IReadOnlyList<Member> members, INamedTypeSymbol symbol)
        {
            // A type shares its member IDs with its base classes, so the IDs reserved by the base classes are also forbidden.
            var reservedIds = new HashSet<int>(GetTypeAndBaseTypes(symbol)
                .SelectMany(type => type.GetAttributes())
                .Where(attribute => attribute.AttributeClass?.Name == "BonReservedMembersAttribute")
                .SelectMany(attribute => attribute.ConstructorArguments)
                .SelectMany(argument => argument.Values)
                .Select(typedConstant => (int)typedConstant.Value));

            if (members.Where(member => reservedIds.Contains(member.Id)).TryGetFirst(out var badMember))
            {
                throw new SourceGenerationException(
                    $"Cannot used reserved ID {badMember.Id} in type '{symbol}'.",
                    6697,
                    symbol);
            }
        }

        private Member TryGetMember(ISymbol symbol)
        {
            var propertySymbol = symbol as IPropertySymbol;
            var fieldSymbol = symbol as IFieldSymbol;

            if (propertySymbol is null && fieldSymbol is null)
            {
                return null;
            }

            if (!(TryGetMemberId(symbol) is int id))
            {
                return null;
            }

            var type = propertySymbol?.Type ?? fieldSymbol.Type;
            var definition = _definitionFactory.GetDefinition(type);
            var name = symbol.Name;
            var hasSetter = propertySymbol is null || propertySymbol.SetMethod != null;

            return new Member(name, id, definition, hasSetter);
        }

        private int? TryGetMemberId(ISymbol symbol)
        {
            var attributes = symbol.GetAttributes();
            int? value = null;
            var hasBonIgnore = false;

            foreach (var attribute in attributes)
            {
                var name = attribute.AttributeClass?.Name;

                if (name == "BonMemberAttribute")
                {
                    var typedConstant = attribute.ConstructorArguments[0];
                    value = (int)typedConstant.Value;
                }
                else if (name == "BonIgnoreAttribute")
                {
                    hasBonIgnore = true;
                }
            }

            // For now, ignore by default, to get rid of all those BonIgnore attributes.
            var shouldIgnore = !value.HasValue;

            // The order of the attributes on the member does not matter.
            if (value.HasValue && hasBonIgnore)
            {
                throw new SourceGenerationException(
                    $"Member '{symbol}' cannot have both a BonMember attribute and a BonIgnore attribute.",
                    9778,
                    symbol);
            }

            if (value < 0)
            {
                // Negative member IDs result in larger schema sizes.
                // Also the line at bookmark 541895765 assumes that the member ID is larger than int.MinValue.
                throw new SourceGenerationException(
                    $"Negative member IDs are not supported. Error in member '{symbol}'.",
                    5347,
                    symbol);
            }

            if (value.HasValue && !symbol.IsAccessible())
            {
                throw new SourceGenerationException(
                    $"The BonMember attribute can only be used on public or internal members. Error in member '{symbol}'.",
                    3348,
                    symbol);
            }

            if (shouldIgnore && ((symbol as IPropertySymbol)?.IsRequired == true || (symbol as IFieldSymbol)?.IsRequired == true))
            {
                throw new SourceGenerationException(
                    $"The 'required' keyword is not allowed on an ignored member. Error in member '{symbol}'.",
                    8791,
                    symbol);
            }

            // A member without a BonMember attribute is ignored. That includes the EqualityContract property of record types.
            return value;
        }

        /// <summary>
        /// Sets <see cref="Member.ConstructorIndex"/> for each member.
        /// </summary>
        private bool SetConstructorIndices(INamedTypeSymbol symbol, IReadOnlyList<Member> members, AttributeData bonObjectAttribute)
        {
            var hasEmptyConstructor = false;
            var dictionary = members.ToDictionary(member => member.Name);

            foreach (var parameters in symbol.InstanceConstructors
                .Where(constructor => constructor.IsAccessible())
                .Select(constructor => constructor.Parameters))
            {
                var count = parameters.Length;
                var i = 0;

                hasEmptyConstructor |= count == 0;

                if (count != members.Count)
                {
                    continue;
                }

                for (; i < count; i++)
                {
                    var parameter = parameters[i];

                    if (!TryFindMember(members, dictionary, parameter.Name, out var member))
                    {
                        break;
                    }

                    if (parameter.Type.GetTypeName() != member.Definition.Type)
                    {
                        break;
                    }

                    member.ConstructorIndex = i;
                }

                if (i == count)
                {
                    return true;
                }
            }

            if (!hasEmptyConstructor)
            {
                throw new SourceGenerationException(
                    $"The class '{symbol}' does not have an accessible empty constructor nor a constructor with the correct " +
                    $"parameter names and types.",
                    2677,
                    symbol);
            }

            if (bonObjectAttribute.TryGetNamedArgumentValue<bool>("ForceNonEmptyConstructor"))
            {
                throw new SourceGenerationException(
                    $"The class '{symbol}' does not have an accessible constructor with the correct parameter names and types.",
                    2677,
                    symbol);
            }

            SetConstructorIndicesForFactoryMethod(members, symbol);

            return false;
        }

        /// <summary>
        /// Finds the member that corresponds to a constructor parameter.
        /// An exact (case-sensitive) name match is preferred. Otherwise a case-insensitive match is used, but only when
        /// it is unambiguous. This way members whose names differ only by case (e.g. "Id" and "id") are supported.
        /// </summary>
        private static bool TryFindMember(
            IReadOnlyList<Member> members,
            Dictionary<string, Member> membersByName,
            string parameterName,
            out Member member)
        {
            if (membersByName.TryGetValue(parameterName, out member))
            {
                return true;
            }

            member = null;

            foreach (var candidate in members)
            {
                if (!string.Equals(candidate.Name, parameterName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (member != null)
                {
                    member = null;
                    return false;
                }

                member = candidate;
            }

            return member != null;
        }

        private static void SetConstructorIndicesForFactoryMethod(IReadOnlyList<Member> members, ISymbol symbol)
        {
            var counter = 0;

            foreach (var member in members)
            {
                if (!member.HasSetter && !member.IsVirtual)
                {
                    throw new SourceGenerationException($"Member '{member.Name}' of class '{symbol}' does not have a setter.", 6172, symbol);
                }

                member.ConstructorIndex = counter++;
            }
        }
    }
}
