using System.Diagnostics;
using System.IO.Compression;

namespace Bon.Benchmarks.Comparison;

/// <summary>
/// Runs <see cref="CoreBenchmarks"/> on both a baseline commit and the working copy, and shows the differences.
/// The benchmarks themselves are those of the working copy in both cases. Only the serializer and the source generator differ.
/// 
/// This does not use BenchmarkDotNet. The speed of the same code can differ by 10% between two processes, and the speed of the
/// machine changes over time. So a reliable comparison needs many processes that alternate between the two versions.
/// BenchmarkDotNet uses separate processes for each benchmark and does not alternate, which is slower and less reliable here.
/// </summary>
internal static class CompareCommand
{
    private const int RoundCount = 12;

    public static async Task Run(string commit)
    {
        var root = await RunProcess("git", ["rev-parse", "--show-toplevel"]);
        var hash = await RunProcess("git", ["rev-parse", "--short", "--verify", commit + "^{commit}"]);
        var directory = Directory.CreateTempSubdirectory("Bon.Benchmarks.");

        try
        {
            Console.WriteLine($"Comparing the working copy with {hash}.");
            var baselineRoot = Path.Combine(directory.FullName, "baseline");
            await ExportCommit(hash, root, baselineRoot);

            var programs = await Task.WhenAll(
                Build(root, baselineRoot, Path.Combine(directory.FullName, "baseline-build")),
                Build(root, root, Path.Combine(directory.FullName, "working-copy-build")));

            var (baseline, workingCopy) = await MeasureAll(programs[0], programs[1]);
            WriteTable(baseline, workingCopy);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task ExportCommit(string hash, string root, string outputDirectory)
    {
        var zipFile = outputDirectory + ".zip";

        // Without the .editorconfig the build fails on warnings that are disabled there.
        await RunProcess("git", ["-C", root, "archive", "-o", zipFile, hash, "Bon.Serializer", "Bon.SourceGeneration", ".editorconfig"]);
        ZipFile.ExtractToDirectory(zipFile, outputDirectory);
    }

    /// <summary>
    /// Builds the benchmarks with the serializer and source generator from <paramref name="bonRoot"/>.
    /// Returns the path of the program.
    /// </summary>
    private static async Task<string> Build(string root, string bonRoot, string outputDirectory)
    {
        var project = Path.Combine(root, "Bon.Benchmarks", "Bon.Benchmarks.csproj");

        // The last two arguments prevent that a background process keeps using the files, because then they cannot be deleted.
        await RunProcess("dotnet", ["build", project, "-c", "Release", $"-p:BonRoot={bonRoot}", $"-p:ArtifactsPath={outputDirectory}",
            "-p:UseSharedCompilation=false", "-nodeReuse:false"]);

        return Path.Combine(outputDirectory, "bin", "Bon.Benchmarks", "release", "Bon.Benchmarks.dll");
    }

    private static async Task<(List<Measurement[]> Baseline, List<Measurement[]> WorkingCopy)> MeasureAll(
        string baselineProgram, string workingCopyProgram)
    {
        // The processes that are started below inherit the affinity.
        PerformanceCores.UseForCurrentProcess();

        var baseline = new List<Measurement[]>();
        var workingCopy = new List<Measurement[]>();

        for (var i = 0; i < RoundCount; i++)
        {
            Console.Write($"\rRound {i + 1} of {RoundCount}");

            // Also alternate which version goes first.
            if (i % 2 == 0)
            {
                baseline.Add(await Measure(baselineProgram));
                workingCopy.Add(await Measure(workingCopyProgram));
            }
            else
            {
                workingCopy.Add(await Measure(workingCopyProgram));
                baseline.Add(await Measure(baselineProgram));
            }
        }

        Console.WriteLine();
        return (baseline, workingCopy);
    }

    private static async Task<Measurement[]> Measure(string program) =>
        (await RunProcess("dotnet", [program, "measure"])).Split('\n').Select(Measurement.Parse).ToArray();

    private static void WriteTable(List<Measurement[]> baseline, List<Measurement[]> workingCopy)
    {
        Console.WriteLine();
        Console.WriteLine("|                   |     Time (ns) |              |       |             | Allocated (bytes) |              |");
        Console.WriteLine("| Benchmark         |      Baseline | Working copy | Ratio | 95% range   |          Baseline | Working copy |");
        Console.WriteLine("|------------------ |--------------:|-------------:|------:|------------ |------------------:|-------------:|");

        for (var i = 0; i < baseline[0].Length; i++)
        {
            var oldTimes = baseline.Select(round => round[i].Nanoseconds).ToArray();
            var newTimes = workingCopy.Select(round => round[i].Nanoseconds).ToArray();
            var (oldTime, newTime) = (oldTimes.Median(), newTimes.Median());
            var (low, high) = GetRange(oldTimes, newTimes);
            var oldBytes = baseline.Select(round => (double)round[i].Bytes).Median();
            var newBytes = workingCopy.Select(round => (double)round[i].Bytes).Median();

            Console.WriteLine(
                $"| {baseline[0][i].Name,-17} | {oldTime,13:N0} | {newTime,12:N0} | {newTime / oldTime,5:0.00} | {low:0.00} - {high:0.00} " +
                $"| {oldBytes,17:N0} | {newBytes,12:N0} |");
        }

        Console.WriteLine();
        Console.WriteLine("The time only differs if 1.00 is outside the range. Run the command again to be sure.");
    }

    /// <summary>
    /// Returns the 95% confidence interval of the ratio, based on how much the ratio changes if random rounds are used (bootstrapping).
    /// </summary>
    private static (double Low, double High) GetRange(double[] oldTimes, double[] newTimes)
    {
        var random = new Random(1);

        var ratios = Enumerable.Range(0, 10_000)
            .Select(_ => random.GetItems(newTimes, newTimes.Length).Median() / random.GetItems(oldTimes, oldTimes.Length).Median())
            .Order()
            .ToArray();

        return (ratios[250], ratios[^251]);
    }

    private static async Task<string> RunProcess(string fileName, string[] args)
    {
        using var process = Process.Start(new ProcessStartInfo(fileName, args) { RedirectStandardOutput = true })!;
        var output = (await process.StandardOutput.ReadToEndAsync()).Trim();
        await process.WaitForExitAsync();

        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"'{fileName} {string.Join(' ', args)}' failed. {output}");
    }
}
