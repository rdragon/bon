using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration
{
    /// <summary>
    /// A method with the UnsafeAccessor attribute, which the generated code uses to do something that C# does not allow:
    /// calling an init accessor on an existing instance, or calling a constructor without setting the required members.
    /// The method is placed in its own class. That class is generic if the type that declares the accessed member is
    /// generic, because the runtime requires the type parameters and their constraints to be the same.
    /// </summary>
    internal sealed class Accessor : IEquatable<Accessor>
    {
        /// <summary>
        /// The name of the method. A type parameter of the user cannot have this name, because the class declares both.
        /// </summary>
        public const string MethodName = "InvokeAccessor";

        /// <summary>
        /// The type parameters of the class, e.g. "&lt;T&gt;", or an empty string.
        /// </summary>
        public string TypeParameters { get; }

        /// <summary>
        /// The constraints of the type parameters, e.g. " where T : class", or an empty string.
        /// </summary>
        public string Constraints { get; }

        /// <summary>
        /// The type arguments to use when calling the method, e.g. "&lt;int&gt;", or an empty string.
        /// </summary>
        public string TypeArguments { get; }

        public string Attribute { get; }

        public string Signature { get; }

        /// <param name="getSignature">Returns the signature, given the names of the type parameters.</param>
        private Accessor(
            INamedTypeSymbol declaringType,
            string attribute,
            Func<IReadOnlyDictionary<ISymbol, string>, string> getSignature)
        {
            var types = new List<INamedTypeSymbol>();

            for (var type = declaringType; type != null; type = type.ContainingType)
            {
                types.Insert(0, type);
            }

            var typeParameters = types.SelectMany(type => type.OriginalDefinition.TypeParameters).ToArray();
            var typeArguments = types.SelectMany(type => type.TypeArguments).Select(type => type.GetTypeName());
            var names = GetUniqueNames(typeParameters);

            TypeParameters = ToList(typeParameters.Select(parameter => names[parameter]));
            TypeArguments = ToList(typeArguments);
            Constraints = string.Concat(typeParameters.Select(parameter => GetConstraintClause(parameter, names)));
            Attribute = attribute;
            Signature = getSignature(names);
        }

        /// <param name="setter">A property setter with the init modifier.</param>
        public static Accessor ForSetter(IMethodSymbol setter)
        {
            var original = setter.OriginalDefinition;
            var modifier = original.ContainingType.IsValueType ? "ref " : "";

            return new Accessor(
                setter.ContainingType,
                GetAttribute("Method", $", Name = \"{original.MetadataName}\""),
                names => $"public static extern void {MethodName}(" +
                    $"{modifier}{original.ContainingType.GetTypeName(names)} target, " +
                    $"{original.Parameters[0].Type.GetTypeName(names)} value);");
        }

        public static Accessor ForConstructor(IMethodSymbol constructor)
        {
            var original = constructor.OriginalDefinition;

            return new Accessor(
                constructor.ContainingType,
                GetAttribute("Constructor", ""),
                names =>
                {
                    var parameters = original.Parameters.Select((parameter, i) =>
                        $"{(parameter.RefKind == RefKind.In ? "in " : "")}{parameter.Type.GetTypeName(names)} p{i}");

                    return $"public static extern {original.ContainingType.GetTypeName(names)} {MethodName}({string.Join(", ", parameters)});";
                });
        }

        /// <summary>
        /// A nested type can reuse the name of a type parameter of its outer type, but one class cannot declare that name
        /// twice. A number is added to the later ones.
        /// </summary>
        private static IReadOnlyDictionary<ISymbol, string> GetUniqueNames(IReadOnlyList<ITypeParameterSymbol> parameters)
        {
            var names = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);
            var usedNames = new HashSet<string>(parameters.Select(parameter => parameter.Name));
            var seenNames = new HashSet<string>();

            foreach (var parameter in parameters)
            {
                var name = parameter.Name;

                if (!seenNames.Add(name))
                {
                    var number = 2;

                    while (!usedNames.Add(parameter.Name + number))
                    {
                        number++;
                    }

                    name = parameter.Name + number;
                }

                names.Add(parameter, name.EscapeKeyword());
            }

            return names;
        }

        private static string GetAttribute(string kind, string arguments) =>
            "[global::System.Runtime.CompilerServices.UnsafeAccessor(" +
            $"global::System.Runtime.CompilerServices.UnsafeAccessorKind.{kind}{arguments})]";

        private static string ToList(IEnumerable<string> items)
        {
            var list = string.Join(", ", items);

            return list.Length == 0 ? "" : $"<{list}>";
        }

        private static string GetConstraintClause(ITypeParameterSymbol parameter, IReadOnlyDictionary<ISymbol, string> names)
        {
            // "allows ref struct" is not repeated, because this version of Roslyn cannot detect it.
            // A ref struct as a type argument of a type that needs an accessor therefore gives error CS9244.
            var constraints = new List<string>();

            if (parameter.HasUnmanagedTypeConstraint)
            {
                constraints.Add("unmanaged");
            }
            else if (parameter.HasValueTypeConstraint)
            {
                constraints.Add("struct");
            }
            else if (parameter.HasReferenceTypeConstraint)
            {
                constraints.Add("class");
            }
            else if (parameter.HasNotNullConstraint)
            {
                constraints.Add("notnull");
            }

            constraints.AddRange(parameter.ConstraintTypes.Select(type => type.GetTypeName(names)));

            if (parameter.HasConstructorConstraint)
            {
                constraints.Add("new()");
            }

            return constraints.Count == 0 ? "" : $" where {names[parameter]} : {string.Join(", ", constraints)}";
        }

        public bool Equals(Accessor other) =>
            other != null &&
            other.TypeParameters == TypeParameters &&
            other.Constraints == Constraints &&
            other.TypeArguments == TypeArguments &&
            other.Attribute == Attribute &&
            other.Signature == Signature;

        public override bool Equals(object obj) => Equals(obj as Accessor);

        public override int GetHashCode() =>
            0.AddHashOf(TypeArguments)
                .AddHashOf(Attribute)
                .AddHashOf(Signature);
    }
}
