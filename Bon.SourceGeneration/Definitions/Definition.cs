using System;
using System.Collections.Generic;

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

        public override string ToString() => Type;

        public virtual IEnumerable<IDefinition> GetInnerDefinitions() => Array.Empty<IDefinition>();

        public bool IsReferenceType => !IsValueType;

        public virtual string TypeForWriter => Type;
    }
}
