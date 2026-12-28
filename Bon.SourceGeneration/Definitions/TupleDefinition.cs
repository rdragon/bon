using System.Collections.Generic;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents a value tuple with two or three items.
    /// </summary>
    internal sealed class TupleDefinition : Definition
    {
        private readonly IReadOnlyList<IDefinition> _itemDefinitions;

        public TupleDefinition(string type, SchemaType schemaType, IReadOnlyList<IDefinition> itemDefinitions) :
            base(type, schemaType, true)
        {
            _itemDefinitions = itemDefinitions;
        }

        // No need to override Equals and GetHashCode because the base implementation is sufficient.

        public override IEnumerable<IDefinition> GetInnerDefinitions() => _itemDefinitions;
    }
}
