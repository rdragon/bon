using System.Diagnostics;
using Bon.Benchmarks.Comparison;

namespace Bon.Benchmarks.Report;

/// <summary>
/// Measures all <see cref="Scenarios"/> once in the current process and writes the results as JSON to the console.
/// Is started many times by <see cref="ReportCommand"/>.
/// </summary>
internal static class ReportMeasureCommand
{
    private static readonly TimeSpan WarmupTime = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan BatchTime = TimeSpan.FromMilliseconds(3);
    private const int BatchCount = 10;

    public static async Task Run()
    {
        MeasureCommand.UseHighPriority();

        var bon = await BonSerializer.CreateAsync(new BonSerializerContext(), new InMemoryLayoutFile());
        var scenarios = new Scenarios(bon);
        var all = scenarios.CreateAll();
        var scaling = scenarios.CreateAllForScaling();

        // All operations are warmed up together, see MeasureCommand.
        var operations = all.Concat(scaling).SelectMany(scenario => new[] { scenario.Write, scenario.Read }).OfType<Operation>().ToArray();

        for (var start = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(start) < WarmupTime;)
        {
            foreach (var operation in operations)
            {
                MeasureCommand.RunBatch(operation.Bon, 5);
                MeasureCommand.RunBatch(operation.MessagePack, 5);
            }
        }

        var round = new Round([.. all.Select(Measure)], [.. scaling.Select(Measure)]);
        Console.WriteLine(JsonSerializer.Serialize(round));
    }

    private static ScenarioRound Measure(Scenario scenario) => new(
        scenario.Group,
        scenario.Name,
        scenario.Description,
        scenario.BonSize,
        scenario.MessagePackSize,
        scenario.Write is { } write ? Measure(write) : null,
        Measure(scenario.Read));

    private static OperationRound Measure(Operation operation)
    {
        var (bonCount, bonBytes) = Prepare(operation.Bon);
        var (messagePackCount, messagePackBytes) = Prepare(operation.MessagePack);
        var bonTimes = new double[BatchCount];
        var messagePackTimes = new double[BatchCount];

        // The two alternate, so that a change in the speed of the machine affects both.
        for (var i = 0; i < BatchCount; i++)
        {
            bonTimes[i] = MeasureCommand.RunBatch(operation.Bon, bonCount).TotalNanoseconds / bonCount;
            messagePackTimes[i] = MeasureCommand.RunBatch(operation.MessagePack, messagePackCount).TotalNanoseconds / messagePackCount;
        }

        // The median ignores batches that were interrupted by something else on the machine.
        return new(bonTimes.Median(), messagePackTimes.Median(), bonBytes, messagePackBytes);
    }

    /// <summary>
    /// Returns how often to run the operation in a batch, and the number of bytes that it allocates.
    /// </summary>
    private static (int Count, long Bytes) Prepare(Func<object> run)
    {
        // Every batch uses each value equally often.
        var count = ValueCycle.Count;

        while (MeasureCommand.RunBatch(run, count) < BatchTime)
        {
            count *= 2;
        }

        return (count, MeasureCommand.GetAllocatedBytes(run, count));
    }
}

/// <summary>
/// The results of one process.
/// </summary>
internal sealed record Round(ScenarioRound[] Scenarios, ScenarioRound[] Scaling);

internal sealed record ScenarioRound(
    string Group, string Name, string Description, int BonSize, int MessagePackSize, OperationRound? Write, OperationRound Read);

internal sealed record OperationRound(double BonNanoseconds, double MessagePackNanoseconds, long BonBytes, long MessagePackBytes);
