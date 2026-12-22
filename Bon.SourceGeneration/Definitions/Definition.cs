using System;
using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a type that can be serialized.
    /// </summary>
    internal abstract class Definition : IDefinition
    {
        public string Type { get; }

        public SchemaType SchemaType { get; }

        public bool IsNullable { get; }

        public string TypeNonNullable { get; }

        public bool IsValueType { get; }

        protected Definition(string type, SchemaType schemaType, bool isValueType) :
            this(type, schemaType, isValueType, schemaType.IsNullable())
        {
        }

        /// <param name="isNullable">
        /// Whether the C# type is a nullable value type or a reference type.
        /// Most definitions can derive this from their schema type, but not all (e.g. decimal? and Guid? share their schema type with
        /// decimal and Guid).
        /// </param>
        protected Definition(string type, SchemaType schemaType, bool isValueType, bool isNullable)
        {
            Type = type;
            SchemaType = schemaType;
            IsNullable = isNullable;
            IsValueType = isValueType;
            TypeNonNullable = isNullable && isValueType ? Helper.SwapNullability(type, isValueType) : type;
        }

        // Equality is important for incremental source generators.
        public override bool Equals(object obj)
        {
            return Equals(obj, new AncestorCollection(0));
        }

        public override int GetHashCode()
        {
            var hashCode = 0;

            AppendHashCode(new AncestorCollection(0), ref hashCode);

            return hashCode;
        }

        public virtual bool Equals(object obj, AncestorCollection ancestors)
        {
            if (!(obj is Definition other))
            {
                return false;
            }

            if (ancestors.FirstCheck(this, other) is bool result)
            {
                return result;
            }

            // We also compare the IsValueType because a struct can become a class and vice versa.
            if (SchemaType != other.SchemaType ||
                Type != other.Type ||
                IsValueType != other.IsValueType)
            {
                return false;
            }

            var innerObjects = GetInnerObjects().ToArray();
            var otherInnerObjects = other.GetInnerObjects().ToArray();

            if (innerObjects.Length != otherInnerObjects.Length)
            {
                return false;
            }

            if (innerObjects.Length == 0)
            {
                return true;
            }

            // The definitions are not removed afterwards. If they are encountered again, there is no need to compare them again.
            // Otherwise the comparison would follow every path, and the number of paths can grow factorially.
            ancestors.Add(this, other);

            for (int i = 0; i < innerObjects.Length; i++)
            {
                if (!innerObjects[i].Equals(otherInnerObjects[i], ancestors))
                {
                    return false;
                }
            }

            return true;
        }

        public virtual void AppendHashCode(AncestorCollection ancestors, ref int hashCode)
        {
            if (ancestors.TryAppendHashCode(this, ref hashCode))
            {
                return;
            }

            hashCode = hashCode.AddHashOf(SchemaType)
                .AddHashOf(Type)
                .AddHashOf(IsValueType);

            // Not removed afterwards, for the same reason as in the Equals method.
            ancestors.Add(this);

            foreach (var obj in GetInnerObjects())
            {
                obj.AppendHashCode(ancestors, ref hashCode);
            }
        }

        public override string ToString() => Type;

        public virtual IEnumerable<IDefinition> GetInnerDefinitions() => Array.Empty<IDefinition>();

        protected virtual IEnumerable<IRecursiveEquatable> GetInnerObjects() => GetInnerDefinitions();

        public bool IsReferenceType => !IsValueType;

        public virtual string TypeForWriter => Type;

        public string ToPrettyString(bool allowRecursion = true)
        {
            var firstLine = $"{Type} - SchemaType:{SchemaType} IsNullable:{IsNullable} Type:{GetType()}";

            if (!allowRecursion)
            {
                return firstLine;
            }

            var moreLines = GetInnerDefinitions().Select(x => "    " + x.ToPrettyString(false));
            return string.Join("\n", new[] { firstLine }.Concat(moreLines));
        }
    }
}
