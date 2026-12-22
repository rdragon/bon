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

        public DictionaryType DictionaryType { get; }

        /// <summary>
        /// The tuple that is the element type of the array schema of this dictionary.
        /// This definition is only used to generate the schema, no tuple writer or reader is generated for it.
        /// </summary>
        public Tuple2Definition EntryDefinition { get; }

        public DictionaryDefinition(
            string type,
            IDefinition keyDefinition,
            IDefinition valueDefinition,
            DictionaryType dictionaryType) : base(type, SchemaType.Array, false)
        {
            KeyDefinition = keyDefinition;
            ValueDefinition = valueDefinition;
            DictionaryType = dictionaryType;

            EntryDefinition = new Tuple2Definition(
                $"({keyDefinition.Type}, {valueDefinition.Type})",
                SchemaType.Tuple2,
                keyDefinition,
                valueDefinition);
        }

        // No need to override Equals and GetHashCode because the base implementation is sufficient.
        // DictionaryType is determined by Type.

        public string GetConstructor(string count)
        {
            return $"new global::System.Collections.Generic.Dictionary<{KeyDefinition.Type}, {ValueDefinition.Type}>({count})";
        }

        public override IEnumerable<IDefinition> GetInnerDefinitions()
        {
            yield return EntryDefinition;
        }
    }

    public enum DictionaryType
    {
        Dictionary,
        IDictionary,
        IReadOnlyDictionary
    }
}
