namespace Bon.Benchmarks.Deserialization.Benchmarks;

public class DeserializeCharArray : ArrayBenchmarkBase<char>
{
    protected override char CreateElement(Random random) => (char)random.Next(32, 127);
}
