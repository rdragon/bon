namespace Bon.Fuzz.Test;

/// <summary>
/// Reads the messages in the directory SavedMessages. These files must stay the same, because they show that messages and layout files
/// that already exist can still be read. A change of the format needs a new directory. To create one, set the environment variable
/// BON_SAVE_MESSAGES to its full path and run <see cref="SaveMessages"/>. The README in SavedMessages tells which version wrote each directory.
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

        foreach (var line in await File.ReadAllLinesAsync(Path.Combine(path, MessagesFile)))
        {
            var parts = line.Split('\t');
            var description = assembly.Pairs[int.Parse(parts[0], CultureInfo.InvariantCulture)]
                .ReadMessage(serializer, Convert.FromBase64String(parts[1]));
            Assert.Equal(parts[2], description);
        }
    }

    [Fact]
    public async Task SaveMessages()
    {
        const int Seed = 1;
        const int MaxMessageLength = 500;

        if (Environment.GetEnvironmentVariable("BON_SAVE_MESSAGES") is not { Length: > 0 } path)
        {
            return;
        }

        Assert.False(Directory.Exists(path), $"The directory {path} already exists. Saved messages must stay the same.");

        var code = RandomTypes.CreateCode(Seed);
        var assembly = TypeCompiler.Compile(code);
        Directory.CreateDirectory(path);
        var serializer = await BonSerializer.CreateAsync(assembly.CreateContext(), new FileSystemLayoutFile(Path.Combine(path, LayoutsFile)));
        var random = new Random(Seed);
        var lines = new List<string>();

        for (var i = 0; i < assembly.Pairs.Count; i++)
        {
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var (message, description) = assembly.Pairs[i].CreateMessage(serializer, random);

                // A message with only null or an empty collection contains little to check.
                if (message.Length <= MaxMessageLength && description is not ("null" or "{}"))
                {
                    lines.Add($"{i}\t{Convert.ToBase64String(message)}\t{description}");
                    break;
                }
            }
        }

        await File.WriteAllTextAsync(Path.Combine(path, TypesFile), code);
        await File.WriteAllLinesAsync(Path.Combine(path, MessagesFile), lines);
    }
}
