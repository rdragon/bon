using System;
using System.Collections.Generic;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a native type that can be serialized.
    /// </summary>
    internal sealed class NativeDefinition : Definition
    {
        private static readonly Dictionary<string, NativeDefinition> _definitions = new Dictionary<string, NativeDefinition>();

        /// <summary>
        /// The name of the type in the names of the methods of NativeSerializer. For example, "Int" or "NullableInt".
        /// </summary>
        public string TypeAlphanumeric { get; }

        /// <summary>
        /// The number of bytes that a value takes up in a message. Null if this depends on the value.
        /// </summary>
        public int? FixedWidth { get; }

        /// <summary>
        /// Whether this is a number that has the same bytes in a message as in memory.
        /// An array or list of these numbers can be read all at once.
        /// </summary>
        public bool IsFixedWidthNumber { get; }

        /// <summary>
        /// The identifier that resolves to the schema for this type.
        /// For example, "global::Bon.Serializer.Schemas.Schema.Int".
        /// </summary>
        public string SchemaIdentifier => $"global::Bon.Serializer.Schemas.Schema.{SchemaType}";

        static NativeDefinition()
        {
            // Bookmark 659516266 (native serialization)
            // For every native type we add a definition.
            // This is the same set of types as can be found at bookmark 293228595.
            // This mapping should be in sync with the mapping at bookmark 988874999.
            Add(new NativeDefinition("string", "String", SchemaType.String, false));

            // The columns are: type, name, schema type, schema type of the nullable form.
            Add("bool", "Bool", SchemaType.Byte, SchemaType.WholeNumber, fixedWidth: 1);
            Add("byte", "Byte", SchemaType.Byte, SchemaType.WholeNumber, fixedWidth: 1, isNumber: true);
            Add("sbyte", "SByte", SchemaType.SByte, SchemaType.SignedWholeNumber, fixedWidth: 1, isNumber: true);
            Add("short", "Short", SchemaType.Short, SchemaType.SignedWholeNumber, fixedWidth: 2, isNumber: true);
            Add("ushort", "UShort", SchemaType.UShort, SchemaType.WholeNumber, fixedWidth: 2, isNumber: true);
            Add("int", "Int", SchemaType.Int, SchemaType.SignedWholeNumber, fixedWidth: 4, isNumber: true);
            Add("uint", "UInt", SchemaType.UInt, SchemaType.WholeNumber, fixedWidth: 4, isNumber: true);
            Add("long", "Long", SchemaType.Long, SchemaType.SignedWholeNumber, fixedWidth: 8, isNumber: true);
            Add("ulong", "ULong", SchemaType.ULong, SchemaType.WholeNumber, fixedWidth: 8, isNumber: true);
            Add("float", "Float", SchemaType.Float, SchemaType.FractionalNumber, fixedWidth: 4, isNumber: true);
            Add("double", "Double", SchemaType.Double, SchemaType.FractionalNumber, fixedWidth: 8, isNumber: true);
            Add("decimal", "Decimal", SchemaType.NullableDecimal, SchemaType.NullableDecimal);
            Add("char", "Char", SchemaType.Char, SchemaType.Char);
            Add("global::System.Guid", "Guid", SchemaType.Guid, SchemaType.Guid);
            Add("global::System.DateTime", "DateTime", SchemaType.Long, SchemaType.SignedWholeNumber, fixedWidth: 8);
            Add("global::System.DateTimeOffset", "DateTimeOffset", SchemaType.Long, SchemaType.SignedWholeNumber, fixedWidth: 8);
            Add("global::System.TimeSpan", "TimeSpan", SchemaType.Long, SchemaType.SignedWholeNumber, fixedWidth: 8);
            Add("global::System.DateOnly", "DateOnly", SchemaType.Date, SchemaType.Date);
            Add("global::System.TimeOnly", "TimeOnly", SchemaType.Long, SchemaType.SignedWholeNumber, fixedWidth: 8);
        }

        private NativeDefinition(
            string type,
            string typeAlphanumeric,
            SchemaType schemaType,
            bool isValueType,
            int? fixedWidth = null,
            bool isFixedWidthNumber = false) : base(type, schemaType, isValueType, !isValueType || type.EndsWith("?"))
        {
            TypeAlphanumeric = typeAlphanumeric;
            FixedWidth = fixedWidth;
            IsFixedWidthNumber = isFixedWidthNumber;
        }

        /// <summary>
        /// Adds a value type and its nullable form.
        /// </summary>
        private static void Add(
            string type,
            string name,
            SchemaType schemaType,
            SchemaType nullableSchemaType,
            int? fixedWidth = null,
            bool isNumber = false)
        {
            Add(new NativeDefinition(type, name, schemaType, true, fixedWidth, isNumber));
            Add(new NativeDefinition(type + "?", "Nullable" + name, nullableSchemaType, true));
        }

        private static void Add(NativeDefinition definition) => _definitions.Add(definition.Type, definition);

        public static NativeDefinition GetNativeDefinition(string type) =>
            TryGetNativeDefinition(type) ??
            throw new ArgumentOutOfRangeException($"Cannot handle '{type}'.", nameof(type), null);

        public static NativeDefinition TryGetNativeDefinition(string type) =>
            _definitions.TryGetValue(type, out var definition) ? definition : null;

        // No need to override Equals and GetHashCode because the base implementation is sufficient.

        public string GetWriteMethodName() => "global::Bon.Serializer.Serialization.NativeSerializer.Write" + TypeAlphanumeric;

        public NativeDefinition SwapNullability() => IsReferenceType ? this : GetNativeDefinition(Helper.SwapNullability(Type, IsValueType));
    }
}
