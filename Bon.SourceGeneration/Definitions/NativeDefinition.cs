using System;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a native type that can be serialized.
    /// </summary>
    internal sealed partial class NativeDefinition : Definition
    {
        public string TypeAlphanumeric { get; }

        /// <summary>
        /// The identifier that resolves to the schema for this type.
        /// For example, "global::Bon.Serializer.Schemas.Schema.Int".
        /// </summary>
        public string SchemaIdentifier { get; }

        /// <summary>
        /// Whether this is a number that has the same bytes in a message as in memory.
        /// An array or list of these numbers can be read all at once.
        /// </summary>
        public bool IsFixedWidthNumber
        {
            get
            {
                switch (Type)
                {
                    case "byte":
                    case "sbyte":
                    case "short":
                    case "ushort":
                    case "int":
                    case "uint":
                    case "long":
                    case "ulong":
                    case "float":
                    case "double":
                        return true;
                    default:
                        return false;
                }
            }
        }

        private NativeDefinition(string type, SchemaType schemaType, bool isValueType, string schemaIdentifier) :
            base(type, schemaType, isValueType, !isValueType || type.EndsWith("?"))
        {
            TypeAlphanumeric = GetTypeAlphanumeric(type);
            SchemaIdentifier = schemaIdentifier;
        }

        // No need to override Equals and GetHashCode because the base implementation is sufficient.

        public string GetWriteMethodName() => "global::Bon.Serializer.Serialization.NativeSerializer.Write" + TypeAlphanumeric;

        public NativeDefinition SwapNullability() => IsReferenceType ? this : GetNativeDefinition(Helper.SwapNullability(Type, IsValueType));

        private static string GetTypeAlphanumeric(string type)
        {
            var prefix = GetPrefix(ref type);

            switch (type)
            {
                case "string": return "String";
                case "bool": return prefix + "Bool";
                case "byte": return prefix + "Byte";
                case "sbyte": return prefix + "SByte";
                case "short": return prefix + "Short";
                case "ushort": return prefix + "UShort";
                case "int": return prefix + "Int";
                case "uint": return prefix + "UInt";
                case "long": return prefix + "Long";
                case "ulong": return prefix + "ULong";
                case "float": return prefix + "Float";
                case "double": return prefix + "Double";
                case "decimal": return prefix + "Decimal";
                case "global::System.Guid": return prefix + "Guid";
                case "char": return prefix + "Char";
                case "global::System.DateTime": return prefix + "DateTime";
                case "global::System.DateTimeOffset": return prefix + "DateTimeOffset";
                case "global::System.TimeSpan": return prefix + "TimeSpan";
                case "global::System.DateOnly": return prefix + "DateOnly";
                case "global::System.TimeOnly": return prefix + "TimeOnly";
                default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }

        private static string GetPrefix(ref string type)
        {
            if (type.EndsWith("?"))
            {
                type = type.Substring(0, type.Length - 1);
                return "Nullable";
            }
            else
            {
                return "";
            }
        }
    }
}
