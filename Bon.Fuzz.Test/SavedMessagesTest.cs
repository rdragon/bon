namespace Bon.Fuzz.Test;

/// <summary>
/// Reads the messages in the directory SavedMessages. These files must stay the same, because they show that messages and layout files
/// that already exist can still be read. A change of the format needs a new directory. To create one, set the environment variable
/// BON_SAVE_MESSAGES to its full path and run <see cref="SaveMessages"/>. It writes messages with a layout file, with Guids as byte arrays,
/// and self-contained messages. The README in SavedMessages tells which version wrote each directory.
/// </summary>
public sealed class SavedMessagesTest
{
    private const string TypesFile = "types.txt";
    private const string LayoutsFile = "layouts";

    /// <summary>
    /// Contains on each line the index of the <see cref="TypePair"/>, the message, and the description of the value.
    /// </summary>
    private const string MessagesFile = "messages.txt";

    private static readonly string _root = Path.Combine(AppContext.BaseDirectory, "SavedMessages");

    public static TheoryData<string> Directories => [.. Directory.GetDirectories(_root).Select(path => Path.GetFileName(path))];

    [Theory]
    [MemberData(nameof(Directories))]
    public async Task ReadMessages(string directory)
    {
        var path = Path.Combine(_root, directory);
        var assembly = TypeCompiler.Compile(await File.ReadAllTextAsync(Path.Combine(path, TypesFile)));
        var layoutFile = new InMemoryLayoutFile();
        using var layouts = File.OpenRead(Path.Combine(path, LayoutsFile));
        await layoutFile.TryAppendAsync(layouts, layoutFile.GetEntityTagNow());
        var serializer = await BonSerializer.CreateAsync(assembly.CreateContext(), layoutFile);

        foreach (var (index, line) in (await File.ReadAllLinesAsync(Path.Combine(path, MessagesFile))).Index())
        {
            var parts = line.Split('\t');
            var exception = Record.Exception(() =>
            {
                var description = assembly.Pairs[int.Parse(parts[0], CultureInfo.InvariantCulture)]
                    .ReadMessage(serializer, Convert.FromBase64String(parts[1]));
                Assert.Equal(parts[2], description);
            });

            Assert.True(exception is null, $"Line {index + 1} of {directory}/{MessagesFile}:\n{exception}");
        }
    }

    [Fact]
    public async Task SaveMessages()
    {
        const int Seed = 1;
        const int AttemptCount = 100;

        // Keeps the files in the repository small.
        const int PreferredMessageLength = 500;

        if (Environment.GetEnvironmentVariable("BON_SAVE_MESSAGES") is not { Length: > 0 } path)
        {
            return;
        }

        Assert.False(Directory.Exists(path), $"The directory {path} already exists. Saved messages must stay the same.");

        var code = RandomTypes.CreateCode(Seed);
        var assembly = TypeCompiler.Compile(code);
        var context = assembly.CreateContext();
        var layoutFile = new InMemoryLayoutFile();
        var defaultSerializer = await BonSerializer.CreateAsync(context, layoutFile);
        var byteArraySerializer = await BonSerializer.CreateAsync(context, layoutFile, new() { WriteGuidAsByteArray = true });
        BonSerializer[] serializers = [defaultSerializer, byteArraySerializer, BonSerializer.Create(context)];
        var random = new Random(Seed);
        var lines = new List<string>();

        foreach (var (serializer, i) in serializers.SelectMany(_ => Enumerable.Range(0, assembly.Pairs.Count), (x, i) => (x, i)))
        {
            // If a type contains no Guid, then the option changes nothing. The message starts with the schema, so any value shows this.
            if (serializer == byteArraySerializer && CreateMessage(defaultSerializer).AsSpan().SequenceEqual(CreateMessage(byteArraySerializer)))
            {
                continue;
            }

            // A message with only null, an empty collection or a collection with only one null contains little to check. The longest message
            // that is short enough is saved, because it contains the most to check. If there is none, because the type or its layouts are
            // too large, then the shortest one.
            var (message, description) = Enumerable.Range(0, AttemptCount)
                .Select(_ => assembly.Pairs[i].CreateMessage(serializer, random))
                .Where(x => x.Description is not ("null" or "{}" or "{null }"))
                .MaxBy(x => x.Message.Length <= PreferredMessageLength ? x.Message.Length : -x.Message.Length);

            lines.Add($"{i}\t{Convert.ToBase64String(message)}\t{description}");

            byte[] CreateMessage(BonSerializer serializer) => assembly.Pairs[i].CreateMessage(serializer, new Random(Seed)).Message;
        }

        // Nothing is saved before this, so that a failure does not leave a directory with only a part of the files.
        Directory.CreateDirectory(path);
        using var layouts = File.Create(Path.Combine(path, LayoutsFile));
        await layoutFile.LoadToAsync(layouts);
        await File.WriteAllTextAsync(Path.Combine(path, TypesFile), code);
        await File.WriteAllLinesAsync(Path.Combine(path, MessagesFile), lines);
    }
}
