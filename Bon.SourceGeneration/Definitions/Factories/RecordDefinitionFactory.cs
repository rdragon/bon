using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
            var isValueType = symbol.IsValueType;
            var isNullable = symbolInfo.IsNullable;
            var hasOnDeserialized = HasOnDeserialized(symbolInfo);

            DefinitionFactory.RequireAccessibleType(symbol);

            return new RecordDefinition(
                symbolInfo.Type,
                Array.Empty<Member>(),
                isValueType,
                false,
                hasOnDeserialized,
                isNullable);
        }

        private bool HasOnDeserialized(SymbolInfo symbolInfo)
        {
            // The first method found is the one that is called by the generated code.
            return GetTypeAndBaseTypes(symbolInfo.Symbol)
                .SelectMany(type => type.GetMembers("OnDeserialized"))
                .OfType<IMethodSymbol>()
                .Where(method => method.Parameters.Length == 0 && !method.IsGenericMethod && _definitionFactory.IsAccessible(method))
                .TryGetFirst(out var onDeserialized) && !onDeserialized.IsStatic;
        }

        public void AddMembers(RecordDefinition definition, INamedTypeSymbol symbol)
        {
            var bonObjectAttribute = RequireBonObjectAttribute(symbol);
            var members = GetMembers(symbol, out var ignoredRequiredSymbol);
            var hasValidConstructor = SetConstructorIndices(symbol, members, bonObjectAttribute, out var constructor);

            if (SetsRequiredMembers(constructor))
            {
                foreach (var member in members)
                {
                    member.RequiresInitializer = false;
                }
            }
            else if (ignoredRequiredSymbol != null)
            {
                throw GetIgnoredRequiredMemberException(ignoredRequiredSymbol);
            }

            definition.Members = members;
            definition.HasValidConstructor = hasValidConstructor;

            if (members.Any(member => member.RequiresInitializer))
            {
                if (symbol.IsValueType && constructor.IsImplicitlyDeclared)
                {
                    definition.CreatesDefaultValue = true;
                }
                else
                {
                    definition.ConstructorAccessor = Accessor.ForConstructor(constructor);
                }
            }
        }

        /// <summary>
        /// Returns all the serializable members ordered by ID, including the members inherited from base classes.
        /// </summary>
        private IReadOnlyList<Member> GetMembers(INamedTypeSymbol symbol, out ISymbol ignoredRequiredSymbol)
        {
            var members = GetDeclaredAndInheritedMembers(symbol, out ignoredRequiredSymbol)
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
        /// <param name="ignoredRequiredSymbol">
        /// An inherited member that has the required keyword but that is not serialized, or null if there is no such member.
        /// This is only allowed if the constructor sets the required members.
        /// </param>
        private IReadOnlyList<Member> GetDeclaredAndInheritedMembers(INamedTypeSymbol symbol, out ISymbol ignoredRequiredSymbol)
        {
            var members = new Dictionary<string, Member>();
            var accessibleSymbols = new Dictionary<string, ISymbol>();
            var overriddenSymbols = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            ignoredRequiredSymbol = null;

            foreach (var type in GetTypeAndBaseTypes(symbol))
            {
                var typeMembers = type.GetMembers();

                foreach (var memberSymbol in typeMembers.Where(member => member is IPropertySymbol || member is IFieldSymbol))
                {
                    if (overriddenSymbols.Contains(memberSymbol))
                    {
                        // This member was already handled together with its override.
                        continue;
                    }

                    var declarations = GetDeclarations(memberSymbol);
                    overriddenSymbols.UnionWith(declarations);

                    if (!(TryGetMemberId(declarations) is int id))
                    {
                        if (IsRequired(memberSymbol))
                        {
                            if (SymbolEqualityComparer.Default.Equals(type, symbol))
                            {
                                throw GetIgnoredRequiredMemberException(memberSymbol);
                            }

                            ignoredRequiredSymbol = ignoredRequiredSymbol ?? memberSymbol;
                        }

                        // A member without a BonMember attribute is ignored.
                        // That includes the EqualityContract property of record types.
                        continue;
                    }

                    if (accessibleSymbols.TryGetValue(memberSymbol.Name, out var hidingSymbol))
                    {
                        // The generated code accesses members by name, so it cannot reach a hidden member.
                        // This is only fine if the hiding member clearly replaces the hidden member.
                        if (members.TryGetValue(memberSymbol.Name, out var hidingMember) && hidingMember.Id == id)
                        {
                            continue;
                        }

                        throw new SourceGenerationException(
                            $"Member '{memberSymbol}' cannot be serialized as part of type '{symbol}' because it is hidden by " +
                            $"'{hidingSymbol}'.",
                            4471,
                            hidingSymbol);
                    }

                    members.Add(memberSymbol.Name, CreateMember(declarations, id));
                }

                // Inaccessible members do not hide the members of a base class from the generated code.
                foreach (var memberSymbol in typeMembers.Where(_definitionFactory.IsAccessible))
                {
                    if (!accessibleSymbols.ContainsKey(memberSymbol.Name))
                    {
                        accessibleSymbols.Add(memberSymbol.Name, memberSymbol);
                    }
                }
            }

            return members.Values.ToArray();
        }

        /// <summary>
        /// Returns the member followed by all the members that it overrides, starting with the most derived one.
        /// </summary>
        private static IReadOnlyList<ISymbol> GetDeclarations(ISymbol symbol)
        {
            var declarations = new List<ISymbol> { symbol };

            for (var property = (symbol as IPropertySymbol)?.OverriddenProperty; property != null; property = property.OverriddenProperty)
            {
                declarations.Add(property);
            }

            return declarations;
        }

        private static bool IsRequired(ISymbol symbol) =>
            (symbol as IPropertySymbol)?.IsRequired == true ||
            (symbol as IFieldSymbol)?.IsRequired == true;

        private static bool SetsRequiredMembers(IMethodSymbol constructor) =>
            constructor.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "SetsRequiredMembersAttribute");

        private static SourceGenerationException GetIgnoredRequiredMemberException(ISymbol symbol) =>
            new SourceGenerationException(
                $"The 'required' keyword is not allowed on an ignored member. Error in member '{symbol}'.",
                8791,
                symbol);

        private static IEnumerable<ITypeSymbol> GetTypeAndBaseTypes(ITypeSymbol symbol)
        {
            for (var type = symbol; type != null; type = type.BaseType)
            {
                yield return type;
            }
        }

        /// <summary>
        /// An error in a type that has no source code, such as Uri, is reported at the member. Otherwise the error would have no location.
        /// </summary>
        private IDefinition GetDefinitionOfMember(ITypeSymbol type, ISymbol member)
        {
            try
            {
                return _definitionFactory.GetDefinition(type);
            }
            catch (SourceGenerationException ex) when (!ex.Diagnostic.Location.IsInSource)
            {
                throw new SourceGenerationException(
                    Diagnostic.Create(ex.Diagnostic.Descriptor, member.TryGetLocation()));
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

            if (members.Where(member => !member.IsVirtual && reservedIds.Contains(member.Id)).TryGetFirst(out var badMember))
            {
                throw new SourceGenerationException(
                    $"Cannot use reserved ID {badMember.Id} in type '{symbol}'.",
                    6697,
                    symbol);
            }
        }

        /// <param name="declarations">See <see cref="GetDeclarations"/>.</param>
        private Member CreateMember(IReadOnlyList<ISymbol> declarations, int id)
        {
            var symbol = declarations[0];

            if (symbol.IsStatic)
            {
                throw new SourceGenerationException(
                    $"The BonMember attribute cannot be used on static members. Error in member '{symbol}'.",
                    2085,
                    symbol);
            }

            if (symbol is IPropertySymbol && !HasAccessibleAccessor(declarations, property => property.GetMethod))
            {
                throw new SourceGenerationException(
                    $"Member '{symbol}' does not have an accessible getter.",
                    5713,
                    symbol);
            }

            var type = (symbol as IPropertySymbol)?.Type ?? ((IFieldSymbol)symbol).Type;
            var definition = GetDefinitionOfMember(type, symbol);

            return new Member(symbol.Name, id, definition, HasAccessibleSetter(declarations))
            {
                // This is changed to false if the constructor turns out to set the required members.
                RequiresInitializer = IsRequired(symbol),
                InitAccessor = TryGetInitAccessor(declarations),
            };
        }

        private bool HasAccessibleSetter(IReadOnlyList<ISymbol> declarations)
        {
            if (declarations[0] is IFieldSymbol field)
            {
                return !field.IsReadOnly;
            }

            return HasAccessibleAccessor(declarations, property => property.SetMethod);
        }

        /// <param name="declarations">The declarations of a property. See <see cref="GetDeclarations"/>.</param>
        private bool HasAccessibleAccessor(IReadOnlyList<ISymbol> declarations, Func<IPropertySymbol, IMethodSymbol> getAccessor)
        {
            // An override does not have to repeat both accessors.
            return declarations
                .Select(declaration => getAccessor((IPropertySymbol)declaration))
                .Where(accessor => accessor != null)
                .TryGetFirst(out var firstAccessor) && _definitionFactory.IsAccessible(firstAccessor);
        }

        /// <summary>
        /// See <see cref="Member.InitAccessor"/>.
        /// </summary>
        private Accessor TryGetInitAccessor(IReadOnlyList<ISymbol> declarations)
        {
            if (!(declarations[0] is IPropertySymbol) || !HasAccessibleSetter(declarations))
            {
                return null;
            }

            // An override does not have to repeat both accessors.
            var setter = declarations
                .Select(declaration => ((IPropertySymbol)declaration).SetMethod)
                .First(method => method != null);

            return setter.IsInitOnly ? Accessor.ForSetter(setter) : null;
        }

        /// <summary>
        /// Returns the ID in the BonMember attribute of the member, or null if the member is not serialized.
        /// If the member is an override without this attribute, then the attribute of the overridden member is used.
        /// </summary>
        /// <param name="declarations">See <see cref="GetDeclarations"/>.</param>
        private int? TryGetMemberId(IReadOnlyList<ISymbol> declarations)
        {
            var symbol = declarations[0];
            int? value = null;
            var hasBonIgnore = false;

            foreach (var declaration in declarations)
            {
                foreach (var attribute in declaration.GetAttributes())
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

                if (value.HasValue)
                {
                    break;
                }
            }

            if (!value.HasValue)
            {
                return null;
            }

            // The order of the attributes on the member does not matter.
            if (hasBonIgnore)
            {
                throw new SourceGenerationException(
                    $"Member '{symbol}' cannot have both a BonMember attribute and a BonIgnore attribute.",
                    9778,
                    symbol);
            }

            if (value < 0 || value == Member.VirtualId)
            {
                // Negative member IDs result in larger schema sizes.
                // Also the line at bookmark 541895765 assumes that the member ID is larger than int.MinValue.
                throw new SourceGenerationException(
                    $"A member ID cannot be negative or int.MaxValue. Error in member '{symbol}'.",
                    5347,
                    symbol);
            }

            if (!_definitionFactory.IsAccessible(symbol))
            {
                var hint = symbol.IsAccessible() ? " This member is declared in another project, so it must be public." : "";

                throw new SourceGenerationException(
                    $"The BonMember attribute can only be used on public or internal members. Error in member '{symbol}'.{hint}",
                    3348,
                    symbol);
            }

            return value;
        }

        /// <summary>
        /// Sets <see cref="Member.ConstructorIndex"/> for each member.
        /// </summary>
        /// <param name="usedConstructor">The constructor that will be called by the generated code.</param>
        private bool SetConstructorIndices(
            INamedTypeSymbol symbol,
            IReadOnlyList<Member> members,
            AttributeData bonObjectAttribute,
            out IMethodSymbol usedConstructor)
        {
            usedConstructor = null;
            var dictionary = members.ToDictionary(member => member.Name);

            foreach (var constructor in symbol.InstanceConstructors.Where(_definitionFactory.IsAccessible))
            {
                var parameters = constructor.Parameters;
                var count = parameters.Length;
                var foundMembers = new HashSet<Member>();
                var i = 0;

                if (count == 0)
                {
                    usedConstructor = constructor;
                }

                if (count != members.Count)
                {
                    continue;
                }

                for (; i < count; i++)
                {
                    var parameter = parameters[i];

                    // Two parameters whose names differ only by case can lead to the same member.
                    if (!TryFindMember(members, dictionary, parameter.Name, out var member) || !foundMembers.Add(member))
                    {
                        break;
                    }

                    // The generated code passes the arguments without a modifier, which does not work for ref and out parameters
                    // and gives a warning for ref readonly parameters.
                    if (!(parameter.RefKind == RefKind.None || parameter.RefKind == RefKind.In) ||
                        parameter.Type.GetTypeName() != member.Definition.Type)
                    {
                        break;
                    }

                    member.ConstructorIndex = i;
                }

                if (i == count)
                {
                    usedConstructor = constructor;

                    foreach (var member in members)
                    {
                        member.DefaultArgument = TryGetDefaultArgument(parameters[member.ConstructorIndex], member.Definition.Type);
                    }

                    return true;
                }
            }

            if (usedConstructor is null)
            {
                throw new SourceGenerationException(
                    $"The class '{symbol}' does not have an accessible empty constructor nor a constructor with the correct " +
                    $"parameter names and types.",
                    2677,
                    symbol);
            }

            if (bonObjectAttribute.TryGetNamedArgumentValue<bool>("RequireAllMembersConstructor"))
            {
                throw new SourceGenerationException(
                    $"The class '{symbol}' does not have an accessible constructor with the correct parameter names and types.",
                    2677,
                    symbol);
            }

            SetConstructorIndicesForSetters(members, symbol);

            return false;
        }

        /// <summary>
        /// See <see cref="Member.DefaultArgument"/>.
        /// </summary>
        private static string TryGetDefaultArgument(IParameterSymbol parameter, string type)
        {
            if (!parameter.HasExplicitDefaultValue)
            {
                return null;
            }

            var literal = TryGetLiteral(parameter.ExplicitDefaultValue);

            // The cast is needed for enums and for the smaller number types.
            return literal is null ? null : $"({type})({literal})";
        }

        /// <summary>
        /// Returns the value written as code, or null for a null value and for a type that has no literal.
        /// </summary>
        private static string TryGetLiteral(object value)
        {
            switch (value)
            {
                case bool x: return x ? "true" : "false";
                case char x: return SyntaxFactory.Literal(x).Text;
                case string x: return SyntaxFactory.Literal(x).Text;
                case sbyte x: return SyntaxFactory.Literal(x).Text;
                case byte x: return SyntaxFactory.Literal(x).Text;
                case short x: return SyntaxFactory.Literal(x).Text;
                case ushort x: return SyntaxFactory.Literal(x).Text;
                case int x: return SyntaxFactory.Literal(x).Text;
                case uint x: return SyntaxFactory.Literal(x).Text;
                case long x: return SyntaxFactory.Literal(x).Text;
                case ulong x: return SyntaxFactory.Literal(x).Text;
                case decimal x: return SyntaxFactory.Literal(x).Text;

                case float x:
                    // Not every runtime writes the sign of a negative zero.
                    if (x == 0) return 1 / x < 0 ? "-0F" : "0F";
                    if (float.IsNaN(x)) return "float.NaN";
                    if (float.IsPositiveInfinity(x)) return "float.PositiveInfinity";
                    if (float.IsNegativeInfinity(x)) return "float.NegativeInfinity";
                    return SyntaxFactory.Literal(x).Text;

                case double x:
                    if (x == 0) return 1 / x < 0 ? "-0D" : "0D";
                    if (double.IsNaN(x)) return "double.NaN";
                    if (double.IsPositiveInfinity(x)) return "double.PositiveInfinity";
                    if (double.IsNegativeInfinity(x)) return "double.NegativeInfinity";
                    // Without the suffix, a whole number would be read as an integer.
                    return SyntaxFactory.Literal(x).Text + "D";

                // This includes a DateTime default, which can only be declared with the DateTimeConstant attribute.
                // That is too rare to support, so the member then gets default(DateTime).
                default: return null;
            }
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

        private static void SetConstructorIndicesForSetters(IReadOnlyList<Member> members, ISymbol symbol)
        {
            var counter = 0;

            foreach (var member in members)
            {
                if (!member.HasSetter && !member.IsVirtual)
                {
                    throw new SourceGenerationException($"Member '{member.Name}' of class '{symbol}' does not have an accessible setter.", 6172, symbol);
                }

                member.ConstructorIndex = counter++;
            }
        }
    }
}
