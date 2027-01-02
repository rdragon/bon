using System.Collections.Generic;
using System.Linq;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents either an interface or an abstract class.
    /// </summary>
    internal sealed class UnionDefinition : Definition, ICustomDefinition, IGeneratedOnlyDefinition
    {
        /// <summary>
        /// All the concrete implementation types of this interface or abstract class ordered by ID.
        /// </summary>
        public IReadOnlyList<UnionMember> Members { get; }

        public UnionDefinition(string type, IReadOnlyList<UnionMember> members) :
            base(type, SchemaType.Union, false)
        {
            Members = members;
        }

        IReadOnlyList<IMember> ICustomDefinition.Members => Members;

        public override IEnumerable<IDefinition> GetInnerDefinitions() => Members.Select(member => member.Definition);

        public IGeneratedOnlyDefinition SwapNullability() => this;
    }

    internal sealed class UnionMember : IMember
    {
        /// <summary>
        /// The ID as defined in the BonDerivedType attribute.
        /// </summary>
        public int Id { get; }

        public IDefinition Definition { get; }

        public UnionMember(int id, IDefinition definition)
        {
            Id = id;
            Definition = definition;
        }

        public override string ToString() => Definition.Type;
    }
}
