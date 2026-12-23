using Bon.SourceGeneration.CodeGenerators;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a class or struct.
    /// </summary>
    internal sealed class RecordDefinition : Definition, ICustomDefinition, ICriticalDefinition
    {
        /// <summary>
        /// The part of the definition that is set after the definition has been created.
        /// It is shared with the definitions created by <see cref="SwapNullability"/>, as that method can be called while the
        /// members are still being determined.
        /// </summary>
        private readonly Contents _contents;

        /// <summary>
        /// All serializable members of the type ordered by ID.
        /// </summary>
        public IReadOnlyList<Member> Members
        {
            get => _contents.Members;
            set => _contents.Members = value;
        }

        /// <summary>
        /// Whether this type has a constructor with for each member a parameter.
        /// If false then a factory method will be generated.
        /// </summary>
        public bool HasValidConstructor
        {
            get => _contents.HasValidConstructor;
            set => _contents.HasValidConstructor = value;
        }

        /// <summary>
        /// Whether this type has a public method called "OnDeserialized" that doesn't accept any parameters.
        /// </summary>
        public bool HasOnDeserialized { get; }

        /// <summary>
        /// Whether every type argument is replaced by a concrete type.
        /// Non-generic types are always considered concrete.
        /// </summary>
        public bool IsConcreteType { get; }

        public RecordDefinition(
            string type,
            IReadOnlyList<Member> members,
            bool isValueType,
            bool hasValidConstructor,
            bool hasOnDeserialized,
            bool isConcreteType,
            bool isNullable) :
            this(
                type,
                new Contents { Members = members, HasValidConstructor = hasValidConstructor },
                isValueType,
                hasOnDeserialized,
                isConcreteType,
                isNullable)
        {
        }

        private RecordDefinition(
            string type,
            Contents contents,
            bool isValueType,
            bool hasOnDeserialized,
            bool isConcreteType,
            bool isNullable) : base(type, GetSchemaType(isNullable), isValueType)
        {
            _contents = contents;
            HasOnDeserialized = hasOnDeserialized;
            IsConcreteType = isConcreteType;
        }

        private static SchemaType GetSchemaType(bool isNullable) =>
            isNullable ? SchemaType.NullableRecord : SchemaType.Record;

        public override bool Equals(object obj, AncestorCollection ancestors)
        {
            if (!(obj is RecordDefinition other))
            {
                return false;
            }

            // IsConcreteType is determined by Type.
            if (HasValidConstructor != other.HasValidConstructor ||
                HasOnDeserialized != other.HasOnDeserialized)
            {
                return false;
            }

            return base.Equals(obj, ancestors);
        }

        public override void AppendHashCode(AncestorCollection ancestors, ref int hashCode)
        {
            hashCode = hashCode.AddHashOf(HasValidConstructor)
                .AddHashOf(HasOnDeserialized);
            base.AppendHashCode(ancestors, ref hashCode);
        }

        IReadOnlyList<IMember> ICustomDefinition.Members => Members;

        /// <summary>
        /// Returns the expression that creates an instance from the variables arg0, arg1, etc.
        /// These variables are numbered by <see cref="Member.ConstructorIndex"/>.
        /// </summary>
        public string GetConstructorCall(CodeGenerator generator)
        {
            var arguments = string.Join(", ", Enumerable.Range(0, Members.Count).Select(i => $"arg{i}"));

            if (generator.TryGetFactoryMethod(this) is string factoryMethod)
            {
                return $"{factoryMethod}({arguments})";
            }

            var assignments = Members
                .Where(member => member.RequiresInitializer)
                .Select(member => $"{member.Identifier} = arg{member.ConstructorIndex}")
                .ToArray();

            var initializer = assignments.Length == 0 ? "" : $" {{ {string.Join(", ", assignments)} }}";

            return $"new {TypeNonNullable}({arguments}){initializer}";
        }

        public override IEnumerable<IDefinition> GetInnerDefinitions() => Members.Select(member => member.Definition);

        protected override IEnumerable<IRecursiveEquatable> GetInnerObjects() => Members;

        public override string TypeForWriter => IsReferenceType && !IsNullable ? $"global::Bon.Serializer.NotNull<{Type}>" : Type;

        public ICriticalDefinition SwapNullability() =>
            new RecordDefinition(
                Helper.SwapNullability(Type, IsValueType),
                _contents,
                IsValueType,
                HasOnDeserialized,
                IsConcreteType,
                !IsNullable);

        /// <summary>
        /// Whether a value of this type can contain another value of this type, directly or via other types.
        /// </summary>
        public bool IsRecursive()
        {
            var visited = new HashSet<string>();
            var stack = new Stack<IDefinition>(GetInnerDefinitions());

            while (stack.Count > 0)
            {
                var definition = stack.Pop();

                if (definition.TypeNonNullable == TypeNonNullable)
                {
                    return true;
                }

                if (visited.Add(definition.TypeNonNullable))
                {
                    foreach (var innerDefinition in definition.GetInnerDefinitions())
                    {
                        stack.Push(innerDefinition);
                    }
                }
            }

            return false;
        }

        private sealed class Contents
        {
            public IReadOnlyList<Member> Members { get; set; }

            public bool HasValidConstructor { get; set; }
        }
    }
}
