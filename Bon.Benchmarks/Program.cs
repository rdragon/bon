using Bon.Benchmarks.Comparison;
using Bon.Benchmarks.Deserialization;
using Bon.Benchmarks.Deserialization.Benchmarks;
using Bon.Benchmarks.Report;

//new Bon.Benchmarks.NumberBenchmarks.WholeNumberBenchmark().SanityCheck();
//new Bon.Benchmarks.NumberBenchmarks.WholeNumberNullableBenchmark().SanityCheck();
//new Bon.Benchmarks.NumberBenchmarks.WholeNumberSignedBenchmark().SanityCheck();
//new Bon.Benchmarks.NumberBenchmarks.Read7BitEncodedIntBenchmark().SanityCheck();
//new Bon.Benchmarks.NumberBenchmarks.Read7BitEncodedInt64Benchmark().SanityCheck();
//await OutputSizeMeasurer.Measure("ArrayOfNumberStruct", () => new DeserializeArrayOfNumberStruct { N = 100_000 });
//await OutputSizeMeasurer.Measure("ArrayOfProduct", () => new DeserializeArrayOfProduct { N = 100_000 });
//await OutputSizeMeasurer.Measure("ArrayOfPerson", () => new DeserializeArrayOfPerson { N = 100_000 });

switch (args)
{
    case ["compare"]: await CompareCommand.Run("HEAD"); break;
    case ["compare", var commit]: await CompareCommand.Run(commit); break;
    case ["measure"]: await MeasureCommand.Run(); break;
    case ["report"]: await ReportCommand.Run(ReportCommand.DefaultRoundCount); break;
    case ["report", var roundCount]: await ReportCommand.Run(int.Parse(roundCount)); break;
    case ["report-measure"]: await ReportMeasureCommand.Run(); break;
    case ["report-startup", var serializer, var layoutFile]: await StartupCommand.Run(serializer, layoutFile); break;
    default: BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args); break;
}
