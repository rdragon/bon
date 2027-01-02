using System.Diagnostics;
using System.Globalization;
using System.Reflection;

namespace Bon.Benchmarks.Comparison;

/// <summary>
/// Measures all <see cref="CoreBenchmarks"/> once in the current process and writes the results to the console.
/// Is started many times by <see cref="CompareCommand"/>.
/// </summary>
internal static class MeasureCommand
{
    private static readonly TimeSpan WarmupTime = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan BatchTime = TimeSpan.FromMilliseconds(5);
    private const int BatchCount = 10;

    public static async Task Run()
    {
        UseHighPriority();

        var instance = new CoreBenchmarks();
        await instance.Setup();

        var benchmarks = typeof(CoreBenchmarks).GetMethods()
            .Where(method => method.IsDefined(typeof(BenchmarkAttribute)))
            .Select(method => (method.Name, Run: method.CreateDelegate<Func<object>>(instance)))
            .ToArray();

        // The runtime needs some time to replace the code by its final optimized version. This happens in the background, so
        // it takes the least time if all benchmarks are warmed up together. If the warmup is too short, the benchmarks with a single
        // object are four times as slow in some of the processes.
        for (var start = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(start) < WarmupTime;)
        {
            foreach (var (_, run) in benchmarks)
            {
                RunBatch(run, 10);
            }
        }

        foreach (var (name, run) in benchmarks)
        {
            var (nanoseconds, bytes) = Measure(run);
            Console.WriteLine(new Measurement(name, nanoseconds, bytes));
        }
    }

    private static (double Nanoseconds, long Bytes) Measure(Func<object> run)
    {
        var count = GetValueCount(run);

        while (RunBatch(run, count) < BatchTime)
        {
            count *= 2;
        }

        var bytes = GetAllocatedBytes(run, count);

        // The median ignores batches that were interrupted by something else on the machine.
        var batches = Enumerable.Range(0, BatchCount).Select(_ => RunBatch(run, count).TotalNanoseconds / count).ToArray();

        return (batches.Median(), bytes);
    }

    /// <summary>
    /// Returns the number of different values that the benchmark uses. Every batch is a multiple of this, so that it uses each value
    /// equally often.
    /// </summary>
    public static int GetValueCount(Func<object> run)
    {
        run();
        return ValueCycle.LastCount;
    }

    public static void UseHighPriority()
    {
        // Other operating systems only allow this for administrators.
        if (OperatingSystem.IsWindows())
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
        }
    }

    /// <summary>
    /// Returns the average number of bytes that a single call allocates.
    /// </summary>
    public static long GetAllocatedBytes(Func<object> run, int count)
    {
        GC.Collect();
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        RunBatch(run, count);

        return (long)Math.Round((GC.GetAllocatedBytesForCurrentThread() - allocatedBefore) / (double)count);
    }

    public static TimeSpan RunBatch(Func<object> run, int count)
    {
        var start = Stopwatch.GetTimestamp();

        for (var i = 0; i < count; i++)
        {
            run();
        }

        return Stopwatch.GetElapsedTime(start);
    }
}

internal readonly record struct Measurement(string Name, double Nanoseconds, long Bytes)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Name} {Nanoseconds} {Bytes}");

    public static Measurement Parse(string line)
    {
        var parts = line.Split(' ');
        return new(parts[0], double.Parse(parts[1], CultureInfo.InvariantCulture), long.Parse(parts[2], CultureInfo.InvariantCulture));
    }
}
