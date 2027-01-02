namespace Bon.Benchmarks;

/// <summary>
/// Returns the next value each time, and starts again after the last one.
/// 
/// With a single value the processor learns its pattern, for example which numbers are null, how long the strings are or in which order
/// the types occur. An application that handles different values does not have that advantage. It can make an operation look more than
/// twice as fast, and not by the same amount for every serializer. So the core benchmarks and the scenarios of the report
/// all use the different values of <see cref="ValueCycle.CreateValues"/>, also if it makes no difference for their type or size.
/// 
/// The benchmarks that derive from <see cref="Deserialization.BenchmarkBase{TIn, TOut}"/> use a single value. They do not need this,
/// because the processor cannot learn the pattern of an array of 100,000 elements. It already cannot with 10,000 objects, but it still
/// can with 10,000 nullable numbers. The other benchmarks with a single value do not need this either, because all their elements
/// have the same size and none is null, so there is no pattern to learn.
/// </summary>
internal sealed class ValueCycle<T>(T[] values)
{
    private int _index;

    public T Next()
    {
        // This is measured as well, so it has to be fast compared to writing a small object.
        var index = _index;
        _index = index + 1 == values.Length ? 0 : index + 1;
        ValueCycle.LastCount = values.Length;

        return values[index];
    }
}

internal static class ValueCycle
{
    /// <summary>
    /// The memory that the different values of a benchmark take together. What matters is the number of unpredictable choices in all
    /// values together, and a value that takes more memory usually contains more of them. So this results in many small values or a few
    /// large ones: about 8000 objects with 6 nullable members, 125 arrays of 1000 nullable numbers, or 7 trees of 1365 objects.
    /// 
    /// No amount is perfect for every type. With half of it the processor still learns a part of the pattern of some values. Writing
    /// 1000 strings is then about 30% faster than with twice this amount, and writing 1000 objects of different types almost 20%. With
    /// this amount that is at most about 10%. But arrays of numbers are mostly copied, and that is fastest if they are in the smallest
    /// caches. Reading them takes up to about 25% longer than with half of it, and more memory makes that worse.
    /// 
    /// The size of the messages is not a good measure, because the message of a tree is almost 20 times as small as the tree.
    /// </summary>
    public const int TotalBytes = 1_000_000;

    /// <summary>
    /// The number of values of the <see cref="ValueCycle{T}"/> that was used last. A batch should run a multiple of this number of times,
    /// so that it uses every value equally often.
    /// </summary>
    public static int LastCount { get; set; }

    public static ValueCycle<T> Create<T>(T[] values) => new(values);

    /// <summary>
    /// Creates different values that together take <see cref="TotalBytes"/> of memory. The memory of a value is what Bon allocates to
    /// read it. So <see cref="Comparison.CompareCommand"/> uses a different number of values for two versions of Bon if one of them
    /// allocates more. That is fine, because the exact number hardly matters.
    /// </summary>
    public static T[] CreateValues<T>(BonSerializer bon, Func<T> factoryMethod)
    {
        var values = new List<T>();

        for (var bytes = 0L; bytes < TotalBytes;)
        {
            var value = factoryMethod();
            var message = bon.Serialize(value);

            // The first time that a type is read, Bon and the runtime also allocate objects that they keep. Their size varies.
            bon.Deserialize<T>(message);

            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            bon.Deserialize<T>(message);
            bytes += GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            values.Add(value);
        }

        return [.. values];
    }
}
