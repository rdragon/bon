namespace Bon.Benchmarks;

public static class ExtensionMethods
{
    public static T[] CreateValues<T>(this int n, Func<T> factoryMethod) =>
        [.. Enumerable.Range(0, n).Select(_ => factoryMethod())];

    public static double Median(this IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }
}
