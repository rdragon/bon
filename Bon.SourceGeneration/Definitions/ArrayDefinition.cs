using System;
using System.Collections.Generic;

namespace Bon.SourceGeneration.Definitions
{
    /// <summary>
    /// Represents any collection type, e.g. <see cref="List{T}"/> or <see cref="IEnumerable{T}"/>.
    /// </summary>
    internal sealed class ArrayDefinition : Definition
    {
        public IDefinition ElementDefinition { get; }

        /// <summary>
        /// The collection type that is used during deserialization.
        /// When this definition is deserialized its actual type will be the read collection type.
        /// The read collection type should be implicitly convertible to the collection type of this definition.
        /// </summary>
        public ReadCollectionType ReadCollectionType { get; }

        /// <summary>
        /// The simplified collection type of this definition.
        /// If this definition supports an indexer then the collection type depends on whether a Count or Length property is available.
        /// Otherwise it is <see cref="CollectionType.Set"/> for the set types and <see cref="CollectionType.IEnumerable"/> for the rest.
        /// </summary>
        public CollectionType CollectionType { get; }

        public ArrayDefinition(
            string type,
            IDefinition elementDefinition,
            ReadCollectionType readCollectionType,
            CollectionType collectionType) : base(type, SchemaType.Array, false)
        {
            ElementDefinition = elementDefinition;
            ReadCollectionType = readCollectionType;
            CollectionType = collectionType;
        }

        // No need to override Equals and GetHashCode because the base implementation is sufficient.
        // ReadCollectionType and CollectionType are determined by Type.

        public string GetConstructor(string count)
        {
            if (ReadCollectionType == ReadCollectionType.Array)
            {
                // The count belongs to the first pair of brackets: an array of int[] is created by "new int[count][]".
                var innerType = ElementDefinition.Type;
                var suffix = "";

                while (innerType.EndsWith("[]"))
                {
                    innerType = innerType.Substring(0, innerType.Length - 2);
                    suffix += "[]";
                }

                return $"new {innerType}[{count}]{suffix}";
            }

            if (ReadCollectionType == ReadCollectionType.List)
            {
                return $"new global::System.Collections.Generic.List<{ElementDefinition.Type}>({count})";
            }

            if (ReadCollectionType == ReadCollectionType.HashSet)
            {
                return $"new global::System.Collections.Generic.HashSet<{ElementDefinition.Type}>({count})";
            }

            throw new InvalidOperationException();
        }

        public override IEnumerable<IDefinition> GetInnerDefinitions()
        {
            yield return ElementDefinition;
        }
    }

    /// <summary>
    /// Array, List, IEnumerable or Set.
    /// The simplified collection type of an <see cref="ArrayDefinition"/>.
    /// </summary>
    public enum CollectionType
    {
        Array,
        List,
        IEnumerable,
        Set,
    }

    /// <summary>
    /// Array, List or HashSet.
    /// The collection type that is used during deserialization.
    /// When an <see cref="ArrayDefinition"/> is deserialized its actual type will be the read collection type.
    /// </summary>
    public enum ReadCollectionType
    {
        Array,
        List,
        HashSet,
    }
}
