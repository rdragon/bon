using System.Security.Cryptography;

namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class FileSystemBlobTest : StorageTestBase, IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "bon-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    private static MemoryStream Stream(params byte[] bytes) => new(bytes);

    private static EntityTag HashOf(byte[] bytes) => new(Convert.ToBase64String(SHA256.HashData(bytes)));

    // The blob

    [Fact]
    public async Task LoadingCreatesAnEmptyFile()
    {
        var blob = new FileSystemBlob(_path);
        var stream = new MemoryStream();

        var entityTag = await blob.LoadToAsync(stream);

        Assert.True(File.Exists(_path));
        Assert.Empty(stream.ToArray());
        Assert.Equal(HashOf([]), entityTag);
    }

    [Fact]
    public async Task EntityTagOfMissingFileIsTheHashOfNothing()
    {
        var blob = new FileSystemBlob(_path);

        Assert.Equal(HashOf([]), await blob.GetEntityTagAsync());
        Assert.True(File.Exists(_path));
    }

    [Fact]
    public async Task AppendsWhenTheEntityTagMatches()
    {
        var blob = new FileSystemBlob(_path);
        var emptyTag = await blob.GetEntityTagAsync();

        var newTag = await blob.TryAppendAsync(Stream(1, 2, 3), emptyTag);

        Assert.Equal(HashOf([1, 2, 3]), newTag);
        Assert.Equal<byte[]>([1, 2, 3], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task AppendsToTheEndOfTheFile()
    {
        var blob = new FileSystemBlob(_path);
        var tag = await blob.TryAppendAsync(Stream(1, 2), await blob.GetEntityTagAsync());

        var newTag = await blob.TryAppendAsync(Stream(3, 4), tag!.Value);

        Assert.Equal(HashOf([1, 2, 3, 4]), newTag);
        Assert.Equal<byte[]>([1, 2, 3, 4], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task DoesNotAppendWhenTheEntityTagDoesNotMatch()
    {
        var blob = new FileSystemBlob(_path);
        var staleTag = await blob.GetEntityTagAsync();
        await blob.TryAppendAsync(Stream(1), staleTag);

        var result = await blob.TryAppendAsync(Stream(2), staleTag);

        Assert.Null(result);
        Assert.Equal<byte[]>([1], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task DoesNotAppendWithAnInvalidEntityTag()
    {
        var blob = new FileSystemBlob(_path);

        Assert.Null(await blob.TryAppendAsync(Stream(1), new EntityTag("invalid")));
        Assert.Null(await blob.TryAppendAsync(Stream(1), new EntityTag(null)));
        Assert.Empty(await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task LoadsTheContentsOfTheFile()
    {
        await File.WriteAllBytesAsync(_path, [9, 8, 7]);
        var blob = new FileSystemBlob(_path);
        var stream = new MemoryStream();

        var entityTag = await blob.LoadToAsync(stream);

        Assert.Equal<byte[]>([9, 8, 7], stream.ToArray());
        Assert.Equal(HashOf([9, 8, 7]), entityTag);
    }

    [Fact]
    public async Task LoadedEntityTagEqualsTheEntityTagAfterAppending()
    {
        var blob = new FileSystemBlob(_path);
        var appendedTag = await blob.TryAppendAsync(Stream(5, 6), await blob.GetEntityTagAsync());

        Assert.Equal(appendedTag, await blob.LoadToAsync(new MemoryStream()));
        Assert.Equal(appendedTag, await blob.GetEntityTagAsync());
    }

    [Fact]
    public async Task EntityTagChangesWhenTheContentsChange()
    {
        var blob = new FileSystemBlob(_path);
        var first = await blob.GetEntityTagAsync();
        await File.WriteAllBytesAsync(_path, [1]);
        var second = await blob.GetEntityTagAsync();
        await File.WriteAllBytesAsync(_path, [2]);
        var third = await blob.GetEntityTagAsync();

        Assert.Equal(HashOf([]), first);
        Assert.Equal(HashOf([1]), second);
        Assert.Equal(HashOf([2]), third);
    }

    [Fact]
    public async Task ReadOnlyBlobCanBeLoaded()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        var blob = new FileSystemBlob(_path, readOnly: true);
        var stream = new MemoryStream();

        await blob.LoadToAsync(stream);

        Assert.Equal<byte[]>([4, 5], stream.ToArray());
        Assert.Equal(HashOf([4, 5]), await blob.GetEntityTagAsync());
    }

    [Fact]
    public async Task ReadOnlyBlobCanLoadAFileThatCannotBeWritten()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        File.SetAttributes(_path, FileAttributes.ReadOnly);

        try
        {
            var stream = new MemoryStream();
            await new FileSystemBlob(_path, readOnly: true).LoadToAsync(stream);

            Assert.Equal<byte[]>([4, 5], stream.ToArray());
        }
        finally
        {
            File.SetAttributes(_path, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task ReadOnlyBlobDoesNotCreateAFile()
    {
        var blob = new FileSystemBlob(_path, readOnly: true);
        var stream = new MemoryStream();

        Assert.Equal(HashOf([]), await blob.LoadToAsync(stream));
        Assert.Equal(HashOf([]), await blob.GetEntityTagAsync());
        Assert.Empty(stream.ToArray());
        Assert.False(File.Exists(_path));
    }

    /// <summary>
    /// The exception contains the path, which makes it easy to find a mistake in the path.
    /// </summary>
    [Fact]
    public async Task ReadOnlyBlobInMissingFolderFails()
    {
        var blob = new FileSystemBlob(Path.Combine(_path, "layouts"), readOnly: true);

        var exception = await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => BonSerializer.CreateAsync(new TestBonSerializerContext(), blob));

        Assert.Contains(_path, exception.Message);
    }

    [Fact]
    public async Task ReadOnlyBlobCanBeLoadedWhileAnotherProcessReadsTheFile()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        using var otherReader = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.Equal(HashOf([4, 5]), await new FileSystemBlob(_path, readOnly: true).GetEntityTagAsync());
    }

    [Fact]
    public async Task ReadOnlyBlobCannotBeAppendedTo()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        var blob = new FileSystemBlob(_path, readOnly: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await blob.TryAppendAsync(Stream(6), await blob.GetEntityTagAsync()));

        Assert.Equal("This blob is read only.", exception.Message);
        Assert.Equal<byte[]>([4, 5], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task CanBeReadWhileAnotherReaderHasTheFileOpen()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        using var otherReader = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var blob = new FileSystemBlob(_path);

        Assert.Equal(HashOf([4, 5]), await blob.GetEntityTagAsync());
        Assert.Equal(HashOf([4, 5]), await blob.LoadToAsync(new MemoryStream()));
    }

    [Fact]
    public async Task FileIsNotLockedBetweenCalls()
    {
        var blob = new FileSystemBlob(_path);
        await blob.TryAppendAsync(Stream(1), await blob.GetEntityTagAsync());

        // Would throw if a file stream was left open.
        await File.WriteAllBytesAsync(_path, [2]);
        File.Delete(_path);
    }

    // Using the blob with a serializer

    [Fact]
    public async Task SerializerSavesItsLayoutsToTheFile()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));

        Assert.True(serializer.FoundNewLayouts);
        Assert.NotEmpty(await File.ReadAllBytesAsync(_path));
        Assert.Equal(serializer.PrintKnownLayouts(), "// -------------\n// KNOWN LAYOUTS\n// -------------\n\n".ReplaceLineEndings() +
            BonSerializer.PrintLayouts(await File.ReadAllBytesAsync(_path)).ReplaceLineEndings() + Environment.NewLine);
    }

    [Fact]
    public async Task SecondSerializerFindsAllLayoutsInTheFile()
    {
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));
        var length = new FileInfo(_path).Length;

        var second = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));

        Assert.False(second.FoundNewLayouts);
        Assert.Equal(length, new FileInfo(_path).Length);
        Assert.Equal(first.LayoutCount, second.LayoutCount);
        Assert.Equal(first.PrintKnownLayouts(), second.PrintKnownLayouts());
    }

    [Fact]
    public async Task SerializersSharingAFileCanReadEachOthersMessages()
    {
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));
        var second = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));

        var bytes = first.Serialize(WithIDog);

        Assert.Equal(WithIDog, second.Deserialize<WithIDog>(bytes));
    }

    [Fact]
    public async Task SerializerLoadsLayoutsThatAnotherWriterAppended()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));
        var layoutCount = serializer.LayoutCount;
        await File.WriteAllBytesAsync(_path, [.. await File.ReadAllBytesAsync(_path), .. GetClassV1Layout(layoutCount + 1)]);

        await serializer.LoadLatestLayoutsAsync();

        Assert.Equal(layoutCount + 1, serializer.LayoutCount);
    }

    [Fact]
    public async Task LatestLayoutsCanBeLoadedByMultipleCallersAtTheSameTime()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));
        var layoutCount = serializer.LayoutCount;
        await File.WriteAllBytesAsync(_path, [.. await File.ReadAllBytesAsync(_path), .. GetClassV1Layout(layoutCount + 1)]);

        await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => Task.Run(serializer.LoadLatestLayoutsAsync)));

        Assert.Equal(layoutCount + 1, serializer.LayoutCount);
    }

    [Fact]
    public async Task ReadOnlyBlobWithAllLayoutsWorks()
    {
        await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path));
        var length = new FileInfo(_path).Length;

        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemBlob(_path, readOnly: true));

        Assert.False(serializer.FoundNewLayouts);
        Assert.Equal(length, new FileInfo(_path).Length);
    }

    [Fact]
    public async Task ReadOnlyBlobThatIsMissingLayoutsFails()
    {
        // The file does not exist yet, so the serializer has layouts to save.
        var blob = new FileSystemBlob(_path, readOnly: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BonSerializer.CreateAsync(new TestBonSerializerContext(), blob));

        Assert.Equal("This blob is read only.", exception.Message);
    }
}
