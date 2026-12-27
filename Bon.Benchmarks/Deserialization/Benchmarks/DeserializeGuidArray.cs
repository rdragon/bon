namespace Bon.Benchmarks.Deserialization.Benchmarks;

public class DeserializeGuidArray : ArrayBenchmarkBase<Guid>
{
    protected override Guid CreateElement(Random random)
    {
        var bytes = new byte[16];
        random.NextBytes(bytes);

        return new Guid(bytes);
    }
}
