using System.Globalization;

namespace Bon.Benchmarks.Deserialization.Benchmarks;

public class DeserializeStringArrayAsDateTimes : ArrayBenchmarkBase<string, DateTime>
{
    protected override string CreateElement(Random random) =>
        new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(random.Next()).ToString("o", CultureInfo.InvariantCulture);
}
