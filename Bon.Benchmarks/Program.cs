using Bon.Benchmarks.Comparison;
using Bon.Benchmarks.Report;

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
