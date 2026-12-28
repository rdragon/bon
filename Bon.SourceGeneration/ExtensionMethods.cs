using Bon.SourceGeneration.Definitions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Bon.SourceGeneration
{
    internal static class ExtensionMethods
    {
        public static void AddEmptyLine(this List<string> lines)
        {
            if (lines.Count == 0)
            {
                return;
            }

            var lastLine = lines[lines.Count - 1];

            if (lastLine == "" || lastLine == "{")
            {
                return;
            }

            lines.Add("");
        }

        public static SymbolInfo GetSymbolInfo(this ITypeSymbol symbol)
        {
            var type = GetTypeName(symbol);
            var isNullable = symbol.IsReferenceType || symbol.IsNullableValueType();

            if (isNullable && symbol.IsValueType && symbol is INamedTypeSymbol named)
            {
                symbol = named.TypeArguments[0];
            }

            var fullName = (symbol as IArrayTypeSymbol)?.IsSZArray == true ? SymbolInfo.ArrayFullName : $"{symbol.ContainingNamespace}.{symbol.MetadataName}";
            var typeArguments = GetTypeArguments(symbol);

            return new SymbolInfo
            {
                // Without this an error message would contain "A" or "A?" depending on the member that refers to the type,
                // and the same error would be reported twice.
                Symbol = symbol.WithNullableAnnotation(NullableAnnotation.None),
                IsNullable = isNullable,
                Type = type,
                FullName = fullName,
                TypeArguments = typeArguments,
            };
        }

        /// <summary>
        /// Returns whether the type is a <see cref="Nullable{T}"/>.
        /// The nullable annotation cannot be used for this. If a generic class has a member of type "T?" and T is an
        /// unconstrained type parameter, then for "int" the type of the member is an annotated "int", not an "int?".
        /// </summary>
        private static bool IsNullableValueType(this ITypeSymbol symbol) =>
            symbol.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

        private static ImmutableArray<ITypeSymbol> GetTypeArguments(ITypeSymbol symbol)
        {
            if (symbol is IArrayTypeSymbol array)
            {
                return ImmutableArray.Create(array.ElementType);
            }

            if (symbol is INamedTypeSymbol named)
            {
                return named.TypeArguments;
            }

            return ImmutableArray<ITypeSymbol>.Empty;
        }

        /// <summary>
        /// Returns the name of the type corresponding to the symbol.
        /// This is the name that is used in the generated code.
        /// For nullable reference types the name does not end with a question mark, as the generated code does
        /// not use the nullable reference type feature.
        /// The name starts with "global::", because otherwise a type or namespace of the user could hide the first part of the name.
        /// Example return values: "int?", "string", "global::System.Collections.Generic.List<int>".
        /// </summary>
        /// <param name="parameterNames">Optional names to use instead of the names of these type parameters.</param>
        public static string GetTypeName(
            this ITypeSymbol symbol,
            IReadOnlyDictionary<ISymbol, string> parameterNames = null)
        {
            if (symbol is ITypeParameterSymbol && parameterNames != null && parameterNames.TryGetValue(symbol, out var parameterName))
            {
                return parameterName;
            }

            if (symbol is IArrayTypeSymbol arraySymbol)
            {
                return $"{GetTypeName(arraySymbol.ElementType, parameterNames)}[{new string(',', arraySymbol.Rank - 1)}]";
            }

            if (symbol is INamedTypeSymbol named)
            {
                if (symbol.IsNullableValueType())
                {
                    return GetTypeName(named.TypeArguments[0], parameterNames) + "?";
                }

                // This is also true for a non-generic type inside a generic type.
                if (named.IsGenericType)
                {
                    return symbol.IsTupleType ?
                        $"({GetTypeArgumentNames(named, parameterNames)})" :
                        GetGenericTypeName(named, parameterNames);
                }
            }

            return symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        }

        private static string GetTypeArgumentNames(INamedTypeSymbol symbol, IReadOnlyDictionary<ISymbol, string> parameterNames) =>
            string.Join(", ", symbol.TypeArguments.Select(type => GetTypeName(type, parameterNames)));

        /// <summary>
        /// Returns the name of a type that is generic or that is nested in a generic type.
        /// </summary>
        private static string GetGenericTypeName(INamedTypeSymbol symbol, IReadOnlyDictionary<ISymbol, string> parameterNames)
        {
            var prefix =
                symbol.ContainingType != null ? GetGenericTypeName(symbol.ContainingType, parameterNames) + "." :
                symbol.ContainingNamespace.IsGlobalNamespace ? "global::" :
                symbol.ContainingNamespace.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ".";

            var suffix = symbol.TypeArguments.Length > 0 ? $"<{GetTypeArgumentNames(symbol, parameterNames)}>" : "";

            return prefix + EscapeKeyword(symbol.Name) + suffix;
        }

        /// <summary>
        /// Returns how the name should be written in code, for example "@class" for "class".
        /// </summary>
        public static string EscapeKeyword(this string name) =>
            SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

        public static bool TryGetFirst<T>(this IEnumerable<T> enumerable, out T first)
        {
            var enumerator = enumerable.GetEnumerator();

            if (enumerator.MoveNext())
            {
                first = enumerator.Current;
                return true;
            }

            first = default;
            return false;
        }

        public static Location TryGetLocation(this ISymbol symbol)
        {
            if (symbol.Locations.Length > 0)
            {
                return symbol.Locations[0];
            }

            return null;
        }

        public static bool IsNullable(this SchemaType schemaType)
        {
            // Bookmark 662349317
            // SchemaType.NullableDecimal is intentionally missing: the runtime (SchemaType.GetSchemaFlags) does treat it as
            // nullable, but both decimal and decimal? use this schema type. Here nullability describes the C# type of a
            // definition, and decimal is not nullable. Native definitions do not use this method for that reason: they derive
            // their nullability from their type name (see NativeDefinition), and enum definitions take it from their underlying
            // native definition. SchemaType.Char, SchemaType.Date and SchemaType.Guid are missing for the
            // same reason: for example, both char and char? use Char.
            return
                schemaType == SchemaType.WholeNumber ||
                schemaType == SchemaType.SignedWholeNumber ||
                schemaType == SchemaType.FractionalNumber ||
                schemaType == SchemaType.NullableRecord ||
                schemaType == SchemaType.NullableTuple2 ||
                schemaType == SchemaType.NullableTuple3 ||
                schemaType == SchemaType.Union ||
                schemaType == SchemaType.Array ||
                schemaType == SchemaType.String;
        }

        public static T TryGetNamedArgumentValue<T>(this AttributeData attributeData, string name)
        {
            var typedConstants = attributeData.NamedArguments.Where(pair => pair.Key == name).Select(pair => pair.Value);
            return typedConstants.TryGetFirst(out var typedConstant) ? (T)typedConstant.Value : default;
        }

        /// <summary>
        /// Returns how many types the type consists of, including itself. For example 3 for List&lt;int[]&gt; and 4 for (int, int, int).
        /// </summary>
        public static int GetTypeCount(this ITypeSymbol symbol)
        {
            if (symbol is IArrayTypeSymbol array)
            {
                return 1 + array.ElementType.GetTypeCount();
            }

            var count = 1;

            // A type inside a generic type also uses the type arguments of that type.
            for (var type = symbol as INamedTypeSymbol; type != null; type = type.ContainingType)
            {
                foreach (var argument in type.TypeArguments)
                {
                    count += argument.GetTypeCount();
                }
            }

            return count;
        }

        /// <summary>
        /// Whether the type is the other type or uses it as a type argument or array element, for example List&lt;int[]&gt; and int.
        /// </summary>
        public static bool Contains(this ITypeSymbol symbol, ISymbol other)
        {
            if (SymbolEqualityComparer.Default.Equals(symbol, other))
            {
                return true;
            }

            if (symbol is IArrayTypeSymbol array)
            {
                return array.ElementType.Contains(other);
            }

            // A type inside a generic type also uses the type arguments of that type.
            for (var type = symbol as INamedTypeSymbol; type != null; type = type.ContainingType)
            {
                if (type.TypeArguments.Any(argument => argument.Contains(other)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the type and all the types it is nested in are accessible.
        /// </summary>
        public static bool IsAccessibleType(this ITypeSymbol symbol)
        {
            for (var type = symbol; type != null; type = type.ContainingType)
            {
                // A type with the file modifier can only be used in its own file.
                if (!type.IsAccessible() || (type as INamedTypeSymbol)?.IsFileLocal == true)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsAccessible(this ISymbol symbol) =>
            symbol.DeclaredAccessibility == Accessibility.Public ||
            symbol.DeclaredAccessibility == Accessibility.Internal ||
            symbol.DeclaredAccessibility == Accessibility.ProtectedOrInternal;
    }
}
