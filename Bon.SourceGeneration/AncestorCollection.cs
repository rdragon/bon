using System.Collections.Generic;

namespace Bon.SourceGeneration
{
    /// <summary>
    /// Keeps track of two chains of objects that have been compared for equality or are in the process of being compared.
    /// </summary>
    internal sealed class AncestorCollection
    {
        /// <summary>
        /// The index of each object in the left chain. The objects are compared by reference.
        /// </summary>
        private readonly Dictionary<object, int> _left = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);

        private readonly Dictionary<object, int> _right = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Checks if <paramref name="x"/> can be found in the left chain (by comparing by reference), and if so, returns
        /// whether <paramref name="y"/> is found in the right chain at the same index.
        /// Returns null if <paramref name="x"/> is not found.
        /// </summary>
        public bool? FirstCheck(object x, object y)
        {
            if (_left.TryGetValue(x, out var leftIndex))
            {
                return _right.TryGetValue(y, out var rightIndex) && leftIndex == rightIndex;
            }

            return null;
        }

        /// <summary>
        /// Adds <paramref name="x"/> to the left chain and <paramref name="y"/> to the right chain.
        /// </summary>
        public void Add(object x, object y)
        {
            _right[y] = _left.Count;
            _left.Add(x, _left.Count);
        }
    }
}
