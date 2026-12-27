namespace Bon.Benchmarks.Deserialization.Benchmarks;

public class DeserializeDateOnlyArray : ArrayBenchmarkBase<DateOnly>
{
    protected override DateOnly CreateElement(Random random) => new DateOnly(2000, 1, 1).AddDays(random.Next(20_000));
}
