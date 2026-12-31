using System.Runtime.InteropServices;

namespace Bon.Serializer.Deserialization;

/// <summary>
/// Reads sets and dictionaries, and throws if too many elements or keys end up in the same bucket of the hash table.
/// Every new element is compared with all other elements in its bucket. So without a limit, a sender who chooses elements that all end up
/// in the same bucket can make the time to read them grow with the square of their number.
/// </summary>
// The alternative is a comparer with a random hash. It would never reject valid data, but it cannot protect types with their own GetHashCode,
// and it stays in the collection, where it makes every lookup a few times slower.
//
// The normal readers do not count the collisions themselves, not even with a counter that is null if there is no limit. That would make
// reading a dictionary of integers more than 10% slower if there is no limit.
public static class CollisionLimiter
{
    /// <summary>
    /// Whether there is a limit that a collection with this number of elements can exceed.
    /// If not, then the methods of this class do not have to be used.
    /// </summary>
    public static bool CanExceedLimit(BonInput input, int count) => count > input.Reader.MaxCollisions;

    public static HashSet<T> ReadSet<T>(BonInput input, int count, Read<T> readElement)
    {
        var set = new HashSet<T>(count);
        var bucketSizes = new int[set.Capacity];

        for (var i = 0; i < count; i++)
        {
            var element = readElement(input);

            if (set.Add(element))
            {
                Count(element, bucketSizes, input.Reader.MaxCollisions);
            }
        }

        return set;
    }

    public static Dictionary<TKey, TValue> ReadDictionary<TKey, TValue>(BonInput input, int count, Read<(TKey, TValue)> readEntry)
        where TKey : notnull
    {
        var dictionary = new Dictionary<TKey, TValue>(count);
        var bucketSizes = new int[dictionary.Capacity];

        for (var i = 0; i < count; i++)
        {
            var (key, value) = readEntry(input);

            if (key is null)
            {
                throw new DeserializationFailedException("A dictionary key is null.");
            }

            // This searches the bucket only once, also if the key already exists.
            CollectionsMarshal.GetValueRefOrAddDefault(dictionary, key, out var exists) = value;

            if (!exists)
            {
                Count(key, bucketSizes, input.Reader.MaxCollisions);
            }
        }

        return dictionary;
    }

    private static void Count<T>(T key, int[] bucketSizes, int maxCollisions)
    {
        // HashSet and Dictionary choose the bucket in the same way. Only for strings they can use another hash code, but they protect
        // themselves against collisions of strings.
        var hashCode = key is null ? 0 : EqualityComparer<T>.Default.GetHashCode(key);

        if (++bucketSizes[(uint)hashCode % (uint)bucketSizes.Length] > maxCollisions)
        {
            throw new DeserializationFailedException(
                $"More than {maxCollisions} elements of a set or keys of a dictionary have colliding hash codes.");
        }
    }
}
