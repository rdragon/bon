namespace Bon.Benchmarks;

/// <summary>
/// Returns the next value each time, and starts again after the last one.
/// 
/// With a single value the processor learns its pattern, for example which numbers are null, how long the strings are or in which order
/// the types occur. An application that handles different values does not have that advantage. It can make an operation look more than
/// twice as fast, and not by the same amount for every serializer. So the core benchmarks and the scenarios of the report
/// all use <see cref="ValueCycle.Count"/> different values, also if it makes no difference for their type or size.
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

        return values[index];
    }
}

internal static class ValueCycle
{
    /// <summary>
    /// The number of different values of each benchmark. A batch should run a multiple of this number of times, so that it uses every
    /// value equally often.
    /// 
    /// With 16 values the processor still learns a part of the pattern of an array of 1000 nullable numbers. With 64 values it learns
    /// slightly less than with 32, but the larger values do not fit in the cache anymore. Writing a tree of 1365 objects then takes twice
    /// as long, also if all 64 trees are equal. With 32 equal trees it takes about a third longer.
    /// </summary>
    public const int Count = 32;

    public static ValueCycle<T> Create<T>(T[] values) => new(values);

    public static T[] CreateValues<T>(Func<T> factoryMethod) => Count.CreateValues(factoryMethod);
}
