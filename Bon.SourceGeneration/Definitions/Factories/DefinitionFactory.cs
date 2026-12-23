using Bon.SourceGeneration.Definitions;
using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace Bon.SourceGeneration.Definitions.Factories
{
    internal sealed class DefinitionFactory
    {
        /// <summary>
        /// Contains the definitions of all records and unions that were encountered since the last call to <see cref="Start"/>,
        /// including the ones that are still being built.
        /// This is what makes recursive types possible. It also prevents that a definition is built again for every path that
        /// leads to it, because the number of paths can grow factorially with the number of types.
        /// </summary>
        private readonly Dictionary<string, IDefinition> _definitions = new Dictionary<string, IDefinition>();

        /// <summary>
        /// The compilation that will contain the generated code.
        /// </summary>
        private Compilation _compilation;

        private readonly RecordDefinitionFactory _recordDefinitionFactory;
        private readonly UnionDefinitionFactory _unionDefinitionFactory;

        public DefinitionFactory()
        {
            _recordDefinitionFactory = new RecordDefinitionFactory(this);
            _unionDefinitionFactory = new UnionDefinitionFactory(this);
        }

        /// <summary>
        /// Should be called before the definition of a type with a BonObject attribute is requested.
        /// </summary>
        /// <param name="compilation">The compilation that will contain the generated code.</param>
        public void Start(Compilation compilation)
        {
            _definitions.Clear();
            _compilation = compilation;
        }

        /// <summary>
        /// Adds a definition that is still being built, so that its members can refer to it.
        /// </summary>
        public void Add(IDefinition definition) => _definitions.Add(definition.Type, definition);

        /// <summary>
        /// Whether the generated code can access the member (of an accessible type).
        /// </summary>
        public bool IsAccessible(ISymbol symbol)
        {
            if (symbol.DeclaredAccessibility == Accessibility.Public)
            {
                return true;
            }

            return symbol.IsAccessible() &&
                (SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, _compilation.Assembly) ||
                symbol.ContainingAssembly.GivesAccessTo(_compilation.Assembly));
        }

        /// <summary>
        /// Whether C# allows a value of the source type to be assigned to a variable of the target type.
        /// User-defined conversions are not considered, because they create another object.
        /// </summary>
        public bool IsAssignableTo(ITypeSymbol source, ITypeSymbol target)
        {
            var conversion = _compilation.ClassifyCommonConversion(source, target);

            return conversion.IsImplicit && !conversion.IsUserDefined;
        }

        /// <summary>
        /// Throws if the generated code cannot access the type.
        /// </summary>
        public static void RequireAccessibleType(ITypeSymbol symbol)
        {
            if (!symbol.IsAccessibleType())
            {
                throw new SourceGenerationException($"Type '{symbol}' should be public or internal.", 1124, symbol);
            }
        }

        public IDefinition GetDefinition(ITypeSymbol symbol)
        {
            var symbolInfo = symbol.GetSymbolInfo();

            if (_definitions.TryGetValue(symbolInfo.Type, out var definition))
            {
                return definition;
            }

            return
                TryGetArrayDefinition(symbolInfo) ??
                NativeDefinition.TryGetNativeDefinition(symbolInfo.Type) ??
                TryGetEnumDefinition(symbolInfo) ??
                TryGetDictionaryDefinition(symbolInfo) ??
                TryGetTuple2Definition(symbolInfo) ??
                TryGetTuple3Definition(symbolInfo) ??
                _unionDefinitionFactory.TryGetUnionDefinition(symbolInfo) ??
                GetRecordDefinition(symbolInfo);
        }

        private RecordDefinition GetRecordDefinition(SymbolInfo symbolInfo)
        {
            var recordDefinition = _recordDefinitionFactory.GetRecordDefinitionWithoutMembers(symbolInfo);

            Add(recordDefinition);
            _recordDefinitionFactory.AddMembers(recordDefinition, symbolInfo.GetNamedTypeSymbol());

            return recordDefinition;
        }

        private ArrayDefinition TryGetArrayDefinition(SymbolInfo symbolInfo)
        {
            if (!(symbolInfo.TryGetArrayInfo() is ArrayInfo arrayInfo))
            {
                return null;
            }

            var elementDefinition = GetDefinition(symbolInfo.TypeArguments[0]);

            return new ArrayDefinition(symbolInfo.Type, elementDefinition, arrayInfo.ReadCollectionType, arrayInfo.CollectionType);
        }

        private IDefinition TryGetDictionaryDefinition(SymbolInfo symbolInfo)
        {
            if (!(symbolInfo.TryGetDictionaryType() is DictionaryType dictionaryType))
            {
                return null;
            }

            var keyDefinition = GetDefinition(symbolInfo.TypeArguments[0]);
            var valueDefinition = GetDefinition(symbolInfo.TypeArguments[1]);

            return new DictionaryDefinition(
                symbolInfo.Type,
                keyDefinition,
                valueDefinition,
                dictionaryType);
        }

        private IDefinition TryGetTuple2Definition(SymbolInfo symbolInfo)
        {
            if (symbolInfo.FullName != "System.ValueTuple`2")
            {
                return null;
            }

            var item1Definition = GetDefinition(symbolInfo.TypeArguments[0]);
            var item2Definition = GetDefinition(symbolInfo.TypeArguments[1]);
            var schemaType = symbolInfo.IsNullable ? SchemaType.NullableTuple2 : SchemaType.Tuple2;

            return new Tuple2Definition(symbolInfo.Type, schemaType, item1Definition, item2Definition);
        }

        private IDefinition TryGetTuple3Definition(SymbolInfo symbolInfo)
        {
            if (symbolInfo.FullName != "System.ValueTuple`3")
            {
                return null;
            }

            var item1Definition = GetDefinition(symbolInfo.TypeArguments[0]);
            var item2Definition = GetDefinition(symbolInfo.TypeArguments[1]);
            var item3Definition = GetDefinition(symbolInfo.TypeArguments[2]);
            var schemaType = symbolInfo.IsNullable ? SchemaType.NullableTuple3 : SchemaType.Tuple3;

            return new Tuple3Definition(
                symbolInfo.Type,
                schemaType,
                item1Definition,
                item2Definition,
                item3Definition);
        }

        private IDefinition TryGetEnumDefinition(SymbolInfo symbolInfo)
        {
            var underlyingSymbol = symbolInfo.TryGetEnumUnderlyingSymbol();

            if (underlyingSymbol is null)
            {
                return null;
            }

            RequireAccessibleType(symbolInfo.Symbol);

            var underlyingDefinition = NativeDefinition.GetNativeDefinition(underlyingSymbol.GetTypeName());

            if (symbolInfo.IsNullable)
            {
                underlyingDefinition = underlyingDefinition.SwapNullability();
            }

            return new EnumDefinition(symbolInfo.Type, underlyingDefinition);
        }
    }
}
