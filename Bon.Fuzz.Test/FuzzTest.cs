using System.Diagnostics;

namespace Bon.Fuzz.Test;

/// <summary>
/// Writes and reads random values of random types, see <see cref="RandomTypes"/> and <see cref="TypePair"/>.
/// The normal test run uses a few fixed seeds. Environment variables add other seeds:
/// <list type="bullet">
/// <item>BON_FUZZ_SECONDS: also use random seeds until this number of seconds has passed.</item>
/// <item>BON_FUZZ_SEED: also use this seed, for example to reproduce a failure.</item>
/// </list>
/// </summary>
public sealed class FuzzTest
{
    /// <summary>
    /// The number of seeds that are used at the same time. Most of the time is spent on compiling the types.
    /// </summary>
    private const int MaxSeedCount = 3;

    /// <summary>
    /// The number of threads per seed. More threads are hardly faster.
    /// </summary>
    private const int ThreadCount = 4;

    [Fact]
    public Task FixedSeeds() => RunAsync([1, 2, 3]);

    [Fact]
    public async Task SeedsFromEnvironment()
    {
        if (GetVariable("BON_FUZZ_SEED") is { } seed)
        {
            await RunAsync([seed]);
        }

        if (GetVariable("BON_FUZZ_SECONDS") is { } seconds)
        {
            await RunAsync(GetRandomSeeds(TimeSpan.FromSeconds(seconds)));
        }
    }

    private static IEnumerable<int> GetRandomSeeds(TimeSpan duration)
    {
        for (var stopwatch = Stopwatch.StartNew(); stopwatch.Elapsed < duration;)
        {
            yield return Random.Shared.Next();
        }
    }

    private static Task RunAsync(IEnumerable<int> seeds) =>
        Parallel.ForEachAsync(seeds, new ParallelOptions { MaxDegreeOfParallelism = MaxSeedCount }, async (seed, _) => await RunAsync(seed));

    private static int? GetVariable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } text ? int.Parse(text, CultureInfo.InvariantCulture) : null;

    private static async Task RunAsync(int seed)
    {
        var code = RandomTypes.CreateCode(seed);
        string[] failures;

        // The file is written first, so that the seed can still be found if the process hangs or crashes.
        // The name contains the process ID, because another test run can use the same seed at the same time.
        var path = Path.Combine(Path.GetTempPath(), $"bon-fuzz-{seed}-{Environment.ProcessId}.cs");
        await File.WriteAllTextAsync(path, code);

        try
        {
            failures = await GetFailuresAsync(code, seed);
        }
        catch (Exception exception)
        {
            failures = [$"The types cannot be used, or a corrupt layout file is not handled well:\n{exception}"];
        }

        TypeModel.Clear();

        if (failures.Length > 0)
        {
            Assert.Fail($"{failures.Length} failures with seed {seed}. The types are in {path}.\n\n{string.Join("\n\n", failures.Take(5))}");
        }

        File.Delete(path);
    }

    private static async Task<string[]> GetFailuresAsync(string code, int seed)
    {
        const int ValueCount = 2;

        var assembly = TypeCompiler.Compile(code);
        var context = assembly.CreateContext();
        await CheckCorruptLayoutFilesAsync(context, new Random(seed));

        (string Name, BonSerializer Serializer, BonSerializer? Reader)[] serializers =
        [
            ("with a layout file", await BonSerializer.CreateAsync(context, new InMemoryLayoutFile()), null),
            ("with Guids as byte arrays", await BonSerializer.CreateAsync(context, new InMemoryLayoutFile(), new() { WriteGuidAsByteArray = true }), null),
            // The reader has another layout file, so it can only use the layouts in the message.
            // It also has a limit that random values do not exceed, because larger sets and dictionaries are then read by other code.
            ("self-contained", BonSerializer.Create(context), await BonSerializer.CreateAsync(context, new InMemoryLayoutFile(), new() { MaxCollisions = 20 })),
        ];

        // The serializers are also used by multiple threads at the same time.
        return Enumerable.Range(0, assembly.Pairs.Count * ValueCount)
            .AsParallel().AsOrdered().WithDegreeOfParallelism(ThreadCount)
            .SelectMany(i => serializers.Select(x => GetFailure(assembly.Pairs[i % assembly.Pairs.Count], x.Name, x.Serializer, x.Reader, seed, i)))
            .OfType<string>()
            .ToArray();
    }

    /// <summary>
    /// A serializer must either load the layout file or throw an exception.
    /// </summary>
    private static async Task CheckCorruptLayoutFilesAsync(IBonSerializerContext context, Random random)
    {
        var layoutFile = new InMemoryLayoutFile();
        await BonSerializer.CreateAsync(context, layoutFile);
        var stream = new MemoryStream();
        await layoutFile.LoadToAsync(stream);
        var bytes = stream.ToArray();

        for (var i = 0; i < 300; i++)
        {
            // A part of the file is what remains if the process stops while it writes the file.
            var corrupt = i % 3 == 0 ? bytes[..random.Next(bytes.Length)] : CorruptData.Create(bytes, random);
            var corruptFile = new InMemoryLayoutFile();
            await corruptFile.TryAppendAsync(new MemoryStream(corrupt), corruptFile.GetEntityTagNow());

            // This does not block, because all methods of the in-memory layout file return a completed task.
            CorruptData.TryRead(corrupt, () => BonSerializer.CreateAsync(context, corruptFile).GetAwaiter().GetResult());
        }
    }

    private static string? GetFailure(TypePair pair, string name, BonSerializer serializer, BonSerializer? reader, int seed, int index)
    {
        try
        {
            pair.CheckRandomValues(serializer, reader, new Random(Combine(seed, index)));
            return null;
        }
        catch (Exception exception)
        {
            return $"{pair.Name}, {name}:\n{exception}";
        }
    }

    /// <summary>
    /// Unlike <see cref="HashCode"/> this gives the same result in every process.
    /// </summary>
    private static int Combine(int seed, int index) => unchecked(seed * 1_000_003 + index);
}
