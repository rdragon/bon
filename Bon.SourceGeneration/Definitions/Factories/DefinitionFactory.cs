using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Bon.SourceGeneration.Definitions.Factories
{
    /// <summary>
    /// Creates the definition of a type and of all types that it refers to.
    /// </summary>
    internal sealed class DefinitionFactory
    {
        /// <summary>
        /// The factories by compilation. All types of a compilation share a factory, because otherwise the definitions of all types that
        /// a type refers to are created again for every type. Then the time would grow quadratically with the number of types.
        /// </summary>
        private static readonly ConditionalWeakTable<Compilation, DefinitionFactory> _factories =
            new ConditionalWeakTable<Compilation, DefinitionFactory>();

        /// <summary>
        /// The maximum number of types that a record consists of, see <see cref="ExtensionMethods.GetTypeCount"/>.
        /// No real type comes close to this.
        /// Without a limit a class Node&lt;T&gt; with a member of type Node&lt;T[]&gt; would lead to an infinite number of types.
        /// The resulting stack overflow would terminate the compiler or IDE.
        /// A limit on the depth would not be enough. For a member of type Node&lt;(T, T, T)&gt; the size of the type triples at every level,
        /// so the name of the type would use all memory at a depth of less than 20.
        /// </summary>
        private const int MaxTypeCount = 100;

        /// <summary>
        /// The maximum number of generic records that are being built at the same time, because each of them is needed by the previous one.
        /// Without this limit there could be a stack overflow before <see cref="MaxTypeCount"/> is reached. For example, if the type arguments
        /// only become larger after a cycle of many classes.
        /// Types that are not generic are not counted, because they cannot lead to an infinite number of types.
        /// A finite chain with more generic records than this is also rejected, for example 201 classes that each refer to the next one via a
        /// class Ref&lt;T&gt;. This is accepted, because it is very rare, the error is documented, and a chain that is a few times longer
        /// would cause a stack overflow anyway.
        /// </summary>
        private const int MaxGenericDepth = 200;

        /// <summary>
        /// Contains the definitions of all records and unions that were encountered,
        /// including the ones that are still being built.
        /// This is what makes recursive types possible. It also prevents that a definition is built again for every path that
        /// leads to it, because the number of paths can grow factorially with the number of types.
        /// </summary>
        private readonly Dictionary<string, IDefinition> _definitions = new Dictionary<string, IDefinition>();

        /// <summary>
        /// The compilation that will contain the generated code.
        /// </summary>
        public Compilation Compilation { get; }

        /// <summary>
        /// See <see cref="MaxGenericDepth"/>.
        /// </summary>
        private int _genericDepth;

        private readonly RecordDefinitionFactory _recordDefinitionFactory;
        private readonly UnionDefinitionFactory _unionDefinitionFactory;

        private DefinitionFactory(Compilation compilation)
        {
            Compilation = compilation;
            _recordDefinitionFactory = new RecordDefinitionFactory(this);
            _unionDefinitionFactory = new UnionDefinitionFactory(this);
        }

        /// <param name="compilation">The compilation that will contain the generated code.</param>
        public static IDefinition GetDefinition(ITypeSymbol symbol, Compilation compilation)
        {
            var factory = _factories.GetValue(compilation, x => new DefinitionFactory(x));

            lock (factory)
            {
                try
                {
                    return factory.GetDefinition(symbol);
                }
                catch
                {
                    // Some definitions are only partly built, so they cannot be used for the next type.
                    factory._definitions.Clear();
                    factory._genericDepth = 0;

                    throw;
                }
            }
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
                (SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, Compilation.Assembly) ||
                symbol.ContainingAssembly.GivesAccessTo(Compilation.Assembly));
        }

        /// <summary>
        /// Whether C# allows a value of the source type to be assigned to a variable of the target type.
        /// User-defined conversions are not considered, because they create another object.
        /// </summary>
        public bool IsAssignableTo(ITypeSymbol source, ITypeSymbol target)
        {
            var conversion = Compilation.ClassifyCommonConversion(source, target);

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

            SourceGenerationException movedException;

            try
            {
                return
                    TryGetArrayDefinition(symbolInfo) ??
                    NativeDefinition.TryGetNativeDefinition(symbolInfo.Type) ??
                    TryGetEnumDefinition(symbolInfo) ??
                    TryGetDictionaryDefinition(symbolInfo) ??
                    TryGetTupleDefinition(symbolInfo) ??
                    _unionDefinitionFactory.TryGetUnionDefinition(symbolInfo) ??
                    GetRecordDefinition(symbolInfo);
            }
            catch (SourceGenerationException ex) when (ex.ShouldMoveTo(symbolInfo.Symbol, Compilation))
            {
                // For example an error in a member that is inherited from a class in another project.
                // If a class without a BonObject attribute inherits from Node<Uri>, then the error is reported at every record that derives
                // from that class, and not at the class itself. This is accepted, because it is rare and the message names the wrong type.
                movedException = new SourceGenerationException(ex, symbolInfo.Symbol);
            }

            // Bookmark 518204773
            // An exception that is thrown inside a catch block keeps the stack of the original exception in use.
            // An error can move up through many types, so throwing inside the block could lead to a stack overflow.
            throw movedException;
        }

        private RecordDefinition GetRecordDefinition(SymbolInfo symbolInfo)
        {
            var symbol = symbolInfo.GetNamedTypeSymbol();
            // This is also true for a non-generic type inside a generic type.
            var isGeneric = symbol.IsGenericType;

            if (symbol.GetTypeCount() > MaxTypeCount || isGeneric && _genericDepth == MaxGenericDepth)
            {
                throw new SourceGenerationException(
                    $"The generic type '{symbol.OriginalDefinition}' leads to too many types. " +
                    "Perhaps it has a member of the same generic type with type arguments that become larger each time?",
                    6358,
                    symbol);
            }

            var recordDefinition = _recordDefinitionFactory.GetRecordDefinitionWithoutMembers(symbolInfo);

            Add(recordDefinition);
            _genericDepth += isGeneric ? 1 : 0;
            // The depth of this recursion can be as large as the longest chain of types that refer to each other. A chain of roughly 700 types
            // causes a stack overflow, which terminates the compiler or IDE. The recursion in the code generators has the
            // same limitation. This is accepted, because such a chain is very rare, no data can be lost, and avoiding
            // the recursion would make all of that code more complex.
            _recordDefinitionFactory.AddMembers(recordDefinition, symbol);
            _genericDepth -= isGeneric ? 1 : 0;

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
            if (!symbolInfo.IsDictionary)
            {
                return null;
            }

            var keyDefinition = GetDefinition(symbolInfo.TypeArguments[0]);
            var valueDefinition = GetDefinition(symbolInfo.TypeArguments[1]);

            return new DictionaryDefinition(
                symbolInfo.Type,
                keyDefinition,
                valueDefinition);
        }

        private IDefinition TryGetTupleDefinition(SymbolInfo symbolInfo)
        {
            SchemaType schemaType;
            var isKeyValuePair = false;

            switch (symbolInfo.FullName)
            {
                case "System.Collections.Generic.KeyValuePair`2": isKeyValuePair = true; goto case "System.ValueTuple`2";
                case "System.ValueTuple`2": schemaType = symbolInfo.IsNullable ? SchemaType.NullableTuple2 : SchemaType.Tuple2; break;
                case "System.ValueTuple`3": schemaType = symbolInfo.IsNullable ? SchemaType.NullableTuple3 : SchemaType.Tuple3; break;
                default: return null;
            }

            var itemDefinitions = symbolInfo.TypeArguments.Select(GetDefinition).ToArray();

            return new TupleDefinition(symbolInfo.Type, schemaType, itemDefinitions, isKeyValuePair);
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
