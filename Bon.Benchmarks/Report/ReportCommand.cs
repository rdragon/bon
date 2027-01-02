using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Bon.Benchmarks.Comparison;
using Microsoft.Win32;

namespace Bon.Benchmarks.Report;

/// <summary>
/// Compares Bon with MessagePack and writes the results to an HTML file.
/// The results of a single process are not reliable, see <see cref="CompareCommand"/>. So this also uses many processes.
/// </summary>
internal static class ReportCommand
{
    public const int DefaultRoundCount = 10;

    /// <summary>
    /// With few rounds the real median is too often outside the range of <see cref="Statistics.GetRange"/>. In a simulation the chance
    /// of that is 25% for 3 rounds, 13% for 7 rounds, and 4% to 9% for 8 to 16 rounds. It does not decrease steadily: for 5 and 6 rounds
    /// it is only 6%, but a lower limit would also allow 7 rounds.
    /// </summary>
    private const int MinRoundCountForRange = 8;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static async Task Run(int roundCount)
    {
        var root = await ProcessRunner.Run("git", ["rev-parse", "--show-toplevel"]);
        var environment = await GetEnvironment(root, roundCount);

        // The processes that are started below inherit the affinity.
        PerformanceCores.UseForCurrentProcess();

        var rounds = await MeasureAll(roundCount);
        var (bonStartup, messagePackStartup, layoutFileSize) = await MeasureStartup(roundCount);

        var report = new Report(
            environment,
            Combine(rounds.Select(round => round.Scenarios).ToArray()),
            Combine(rounds.Select(round => round.Scaling).ToArray()),
            new(bonStartup, messagePackStartup, layoutFileSize));

        var path = Path.GetFullPath(Path.Combine(root, "docs", "performance.html"));
        await File.WriteAllTextAsync(path, CreateHtml(report));
        WriteSummary(report);
        Console.WriteLine($"The report has been written to {path}");
    }

    private static async Task<ReportEnvironment> GetEnvironment(string root, int roundCount)
    {
        var commit = await ProcessRunner.Run("git", ["rev-parse", "--short", "HEAD"]);
        var changes = await ProcessRunner.Run("git", ["-C", root, "status", "--porcelain", "--", "Bon.Serializer", "Bon.SourceGeneration"]);

        return new(
            DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            changes == "" ? commit : $"{commit} with uncommitted changes",
            GetVersion(typeof(MessagePackSerializer).Assembly),
            RuntimeInformation.FrameworkDescription,
            RuntimeInformation.OSDescription,
            GetProcessorName(),
            roundCount,
            ValueCycle.TotalBytes);
    }

    private static string GetVersion(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    private static string GetProcessorName() =>
        OperatingSystem.IsWindows() &&
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) is string name
            ? name.Trim()
            : RuntimeInformation.ProcessArchitecture.ToString();

    private static async Task<List<Round>> MeasureAll(int roundCount)
    {
        var rounds = new List<Round>();

        for (var i = 0; i < roundCount; i++)
        {
            Console.Write($"\rRound {i + 1} of {roundCount}");
            rounds.Add(JsonSerializer.Deserialize<Round>(await RunSelf("report-measure"))!);
        }

        Console.WriteLine();
        return rounds;
    }

    private static async Task<(double Bon, double MessagePack, long LayoutFileSize)> MeasureStartup(int roundCount)
    {
        var directory = Directory.CreateTempSubdirectory("Bon.Benchmarks.");

        try
        {
            var layoutFile = Path.Combine(directory.FullName, "layouts");
            var bon = new List<double>();
            var messagePack = new List<double>();

            // The first run creates the layout file. An application only does that once.
            await Measure(StartupCommand.Bon);

            for (var i = 0; i < roundCount; i++)
            {
                bon.Add(await Measure(StartupCommand.Bon));
                messagePack.Add(await Measure(StartupCommand.MessagePack));
            }

            return (bon.Median(), messagePack.Median(), new FileInfo(layoutFile).Length);

            async Task<double> Measure(string serializer) =>
                double.Parse(await RunSelf("report-startup", serializer, layoutFile), CultureInfo.InvariantCulture);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Without a concurrent garbage collector there is no background thread that makes the times of the large values unreliable.
    /// </summary>
    private static Task<string> RunSelf(params string[] args) =>
        ProcessRunner.Run("dotnet", [typeof(ReportCommand).Assembly.Location, .. args], ("DOTNET_gcConcurrent", "0"));

    private static ScenarioResult[] Combine(ScenarioRound[][] rounds) =>
        [.. rounds[0].Select((scenario, i) => Combine(rounds.Select(round => round[i]).ToArray()))];

    private static ScenarioResult Combine(ScenarioRound[] rounds)
    {
        var first = rounds[0];

        return new(
            first.Group,
            first.Name,
            first.Description,
            first.BonSize,
            first.MessagePackSize,
            first.Write is null ? null : Combine(rounds.Select(round => round.Write!).ToArray()),
            Combine(rounds.Select(round => round.Read).ToArray()));
    }

    private static OperationResult Combine(OperationRound[] rounds)
    {
        var ratios = rounds.Select(round => round.MessagePackNanoseconds / round.BonNanoseconds).ToArray();
        (double Low, double High)? range = ratios.Length < MinRoundCountForRange
            ? null
            : Statistics.GetRange(random => random.GetItems(ratios, ratios.Length).Median());

        return new(
            rounds.Select(round => round.BonNanoseconds).Median(),
            rounds.Select(round => round.MessagePackNanoseconds).Median(),
            ratios.Median(),
            range?.Low,
            range?.High,
            (long)Math.Round(rounds.Select(round => (double)round.BonBytes).Median()),
            (long)Math.Round(rounds.Select(round => (double)round.MessagePackBytes).Median()));
    }

    private static string CreateHtml(Report report)
    {
        using var stream = typeof(ReportCommand).Assembly.GetManifestResourceStream("ReportTemplate.html")!;
        using var reader = new StreamReader(stream);

        // The default encoder of JsonSerializer escapes the character '<', so the data cannot end the script element.
        return reader.ReadToEnd().Replace("\"REPORT_DATA\"", JsonSerializer.Serialize(report, JsonOptions));
    }

    private static void WriteSummary(Report report)
    {
        Console.WriteLine();
        Console.WriteLine("How many times as fast Bon is as MessagePack, and the size of the message (bytes)");
        Console.WriteLine();
        Console.WriteLine("| Scenario                       | Write | Read  |   Bon size | MessagePack size |");
        Console.WriteLine("|------------------------------- |------:|------:|-----------:|-----------------:|");

        foreach (var scenario in report.Scenarios)
        {
            Console.WriteLine(
                $"| {scenario.Name,-30} | {scenario.Write?.Ratio,5:0.00} | {scenario.Read.Ratio,5:0.00} " +
                $"| {scenario.BonSize,10:N0} | {scenario.MessagePackSize,16:N0} |");
        }

        Console.WriteLine();
    }
}

internal sealed record Report(ReportEnvironment Environment, ScenarioResult[] Scenarios, ScenarioResult[] Scaling, StartupResult Startup);

internal sealed record ReportEnvironment(
    string Date, string BonCommit, string MessagePackVersion, string Runtime, string OperatingSystem, string Processor, int RoundCount,
    int ValueBytes);

internal sealed record ScenarioResult(
    string Group, string Name, string Description, int BonSize, int MessagePackSize, OperationResult? Write, OperationResult Read);

/// <param name="Ratio">How many times as fast Bon is as MessagePack.</param>
/// <param name="Low">The lower bound of the 95% confidence interval of the ratio. Null if there are too few rounds.</param>
/// <param name="High">The upper bound of the 95% confidence interval of the ratio. Null if there are too few rounds.</param>
internal sealed record OperationResult(
    double BonNanoseconds, double MessagePackNanoseconds, double Ratio, double? Low, double? High, long BonBytes, long MessagePackBytes);

internal sealed record StartupResult(double BonMilliseconds, double MessagePackMilliseconds, long LayoutFileSize);
