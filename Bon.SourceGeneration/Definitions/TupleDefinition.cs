using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a value tuple with two or three items, or a KeyValuePair, which is serialized like a tuple with two items.
    /// </summary>
    internal sealed class TupleDefinition : Definition
    {
        private readonly IReadOnlyList<IDefinition> _itemDefinitions;
        private readonly bool _isKeyValuePair;

        public TupleDefinition(
            string type,
            SchemaType schemaType,
            IReadOnlyList<IDefinition> itemDefinitions,
            bool isKeyValuePair = false) : base(type, schemaType, true)
        {
            _itemDefinitions = itemDefinitions;
            _isKeyValuePair = isKeyValuePair;
        }

        /// <summary>
        /// The names of the fields or properties that contain the items.
        /// </summary>
        public IEnumerable<string> ItemNames =>
            _isKeyValuePair ? new[] { "Key", "Value" } : _itemDefinitions.Select((_, i) => $"Item{i + 1}");

        public string GetConstructor(string items) => _isKeyValuePair ? $"new {TypeNonNullable}({items})" : $"({items})";

        public override IEnumerable<IDefinition> GetInnerDefinitions() => _itemDefinitions;
    }
}
