using System.Globalization;

namespace Bon.Benchmarks.Deserialization.Benchmarks;

public class DeserializeStringArrayAsInts : ArrayBenchmarkBase<string, int>
{
    protected override string CreateElement(Random random) => random.Next().ToString(CultureInfo.InvariantCulture);
}
