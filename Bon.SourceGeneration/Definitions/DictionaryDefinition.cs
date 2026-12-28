using System.Collections.Generic;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a dictionary type.
    /// A dictionary is serialized as an array of key/value tuples, so its schema is an array schema with a single
    /// two-element tuple as schema argument.
    /// </summary>
    internal sealed class DictionaryDefinition : Definition
    {
        public IDefinition KeyDefinition { get; }

        public IDefinition ValueDefinition { get; }

        /// <summary>
        /// The tuple that is the element type of the array schema of this dictionary.
        /// This definition is only used to generate the schema, no tuple writer or reader is generated for it.
        /// </summary>
        public TupleDefinition EntryDefinition { get; }

        public DictionaryDefinition(
            string type,
            IDefinition keyDefinition,
            IDefinition valueDefinition) : base(type, SchemaType.Array, false)
        {
            KeyDefinition = keyDefinition;
            ValueDefinition = valueDefinition;

            EntryDefinition = new TupleDefinition(
                $"({keyDefinition.Type}, {valueDefinition.Type})",
                SchemaType.Tuple2,
                new[] { keyDefinition, valueDefinition });
        }

        // No need to override Equals and GetHashCode because the base implementation is sufficient.

        public string GetConstructor(string count)
        {
            return $"new global::System.Collections.Generic.Dictionary<{KeyDefinition.Type}, {ValueDefinition.Type}>({count})";
        }

        public override IEnumerable<IDefinition> GetInnerDefinitions()
        {
            yield return EntryDefinition;
        }
    }
}
