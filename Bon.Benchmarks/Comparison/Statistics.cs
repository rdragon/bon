namespace Bon.Benchmarks.Comparison;

internal static class Statistics
{
    /// <summary>
    /// Returns the 95% confidence interval of a ratio, based on how much the ratio changes if random rounds are used (bootstrapping).
    /// </summary>
    /// <param name="getRatio">Returns the ratio based on random rounds.</param>
    public static (double Low, double High) GetRange(Func<Random, double> getRatio)
    {
        var random = new Random(1);
        var ratios = Enumerable.Range(0, 10_000).Select(_ => getRatio(random)).Order().ToArray();

        return (ratios[250], ratios[^251]);
    }
}
