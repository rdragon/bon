using System.Security.Cryptography;

namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class FileSystemLayoutFileTest : StorageTestBase, IDisposable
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

    // The layout file

    [Fact]
    public async Task LoadingCreatesAnEmptyFile()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        var stream = new MemoryStream();

        var entityTag = await layoutFile.LoadToAsync(stream);

        Assert.True(File.Exists(_path));
        Assert.Empty(stream.ToArray());
        Assert.Equal(HashOf([]), entityTag);
    }

    [Fact]
    public async Task EntityTagOfMissingFileIsTheHashOfNothing()
    {
        var layoutFile = new FileSystemLayoutFile(_path);

        Assert.Equal(HashOf([]), await layoutFile.GetEntityTagAsync());
        Assert.True(File.Exists(_path));
    }

    [Fact]
    public async Task AppendsWhenTheEntityTagMatches()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        var emptyTag = await layoutFile.GetEntityTagAsync();

        var newTag = await layoutFile.TryAppendAsync(Stream(1, 2, 3), emptyTag);

        Assert.Equal(HashOf([1, 2, 3]), newTag);
        Assert.Equal<byte[]>([1, 2, 3], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task AppendsToTheEndOfTheFile()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        var tag = await layoutFile.TryAppendAsync(Stream(1, 2), await layoutFile.GetEntityTagAsync());

        var newTag = await layoutFile.TryAppendAsync(Stream(3, 4), tag!.Value);

        Assert.Equal(HashOf([1, 2, 3, 4]), newTag);
        Assert.Equal<byte[]>([1, 2, 3, 4], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task DoesNotAppendWhenTheEntityTagDoesNotMatch()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        var staleTag = await layoutFile.GetEntityTagAsync();
        await layoutFile.TryAppendAsync(Stream(1), staleTag);

        var result = await layoutFile.TryAppendAsync(Stream(2), staleTag);

        Assert.Null(result);
        Assert.Equal<byte[]>([1], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task FailedAppendDoesNotChangeTheFile()
    {
        await File.WriteAllBytesAsync(_path, [1, 2]);
        var layoutFile = new FullDiskLayoutFile(_path);
        var tag = await layoutFile.GetEntityTagAsync();

        var exception = await Assert.ThrowsAsync<IOException>(() => layoutFile.TryAppendAsync(Stream(3, 4, 5), tag));

        Assert.Equal("The disk is full.", exception.Message);
        Assert.Equal<byte[]>([1, 2], await File.ReadAllBytesAsync(_path));
    }

    /// <summary>
    /// Only the first byte that is appended fits on the disk.
    /// </summary>
    private sealed class FullDiskLayoutFile(string path) : FileSystemLayoutFile(path)
    {
        protected override Stream GetFileStream(bool forAppending) => forAppending ? new FullDiskStream(_path) : base.GetFileStream(false);
    }

    private sealed class FullDiskStream(string path) :
        FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None, bufferSize: 0)
    {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            Write(buffer, offset, 1);
            throw new IOException("The disk is full.");
        }
    }

    [Fact]
    public async Task DoesNotAppendWithAnInvalidEntityTag()
    {
        var layoutFile = new FileSystemLayoutFile(_path);

        Assert.Null(await layoutFile.TryAppendAsync(Stream(1), new EntityTag("invalid")));
        Assert.Null(await layoutFile.TryAppendAsync(Stream(1), new EntityTag(null)));
        Assert.Empty(await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task LoadsTheContentsOfTheFile()
    {
        await File.WriteAllBytesAsync(_path, [9, 8, 7]);
        var layoutFile = new FileSystemLayoutFile(_path);
        var stream = new MemoryStream();

        var entityTag = await layoutFile.LoadToAsync(stream);

        Assert.Equal<byte[]>([9, 8, 7], stream.ToArray());
        Assert.Equal(HashOf([9, 8, 7]), entityTag);
    }

    [Fact]
    public async Task LoadedEntityTagEqualsTheEntityTagAfterAppending()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        var appendedTag = await layoutFile.TryAppendAsync(Stream(5, 6), await layoutFile.GetEntityTagAsync());

        Assert.Equal(appendedTag, await layoutFile.LoadToAsync(new MemoryStream()));
        Assert.Equal(appendedTag, await layoutFile.GetEntityTagAsync());
    }

    [Fact]
    public async Task EntityTagChangesWhenTheContentsChange()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        var first = await layoutFile.GetEntityTagAsync();
        await File.WriteAllBytesAsync(_path, [1]);
        var second = await layoutFile.GetEntityTagAsync();
        await File.WriteAllBytesAsync(_path, [2]);
        var third = await layoutFile.GetEntityTagAsync();

        Assert.Equal(HashOf([]), first);
        Assert.Equal(HashOf([1]), second);
        Assert.Equal(HashOf([2]), third);
    }

    [Fact]
    public async Task ReadOnlyLayoutFileCanBeLoaded()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        var layoutFile = new FileSystemLayoutFile(_path, readOnly: true);
        var stream = new MemoryStream();

        await layoutFile.LoadToAsync(stream);

        Assert.Equal<byte[]>([4, 5], stream.ToArray());
        Assert.Equal(HashOf([4, 5]), await layoutFile.GetEntityTagAsync());
    }

    [Fact]
    public async Task ReadOnlyLayoutFileCanLoadAFileThatCannotBeWritten()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        File.SetAttributes(_path, FileAttributes.ReadOnly);

        try
        {
            var stream = new MemoryStream();
            await new FileSystemLayoutFile(_path, readOnly: true).LoadToAsync(stream);

            Assert.Equal<byte[]>([4, 5], stream.ToArray());
        }
        finally
        {
            File.SetAttributes(_path, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task ReadOnlyLayoutFileDoesNotCreateAFile()
    {
        var layoutFile = new FileSystemLayoutFile(_path, readOnly: true);
        var stream = new MemoryStream();

        Assert.Equal(HashOf([]), await layoutFile.LoadToAsync(stream));
        Assert.Equal(HashOf([]), await layoutFile.GetEntityTagAsync());
        Assert.Empty(stream.ToArray());
        Assert.False(File.Exists(_path));
    }

    /// <summary>
    /// The exception contains the path, which makes it easy to find a mistake in the path.
    /// </summary>
    [Fact]
    public async Task ReadOnlyLayoutFileInMissingFolderFails()
    {
        var layoutFile = new FileSystemLayoutFile(Path.Combine(_path, "layouts"), readOnly: true);

        var exception = await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile));

        Assert.Contains(_path, exception.Message);
    }

    [Fact]
    public async Task ReadOnlyLayoutFileCanBeLoadedWhileAnotherProcessReadsTheFile()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        using var otherReader = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.Equal(HashOf([4, 5]), await new FileSystemLayoutFile(_path, readOnly: true).GetEntityTagAsync());
    }

    [Fact]
    public async Task ReadOnlyLayoutFileCannotBeAppendedTo()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        var layoutFile = new FileSystemLayoutFile(_path, readOnly: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await layoutFile.TryAppendAsync(Stream(6), await layoutFile.GetEntityTagAsync()));

        Assert.Equal("This layout file is read only.", exception.Message);
        Assert.Equal<byte[]>([4, 5], await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task CanBeReadWhileAnotherReaderHasTheFileOpen()
    {
        await File.WriteAllBytesAsync(_path, [4, 5]);
        using var otherReader = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var layoutFile = new FileSystemLayoutFile(_path);

        Assert.Equal(HashOf([4, 5]), await layoutFile.GetEntityTagAsync());
        Assert.Equal(HashOf([4, 5]), await layoutFile.LoadToAsync(new MemoryStream()));
    }

    [Fact]
    public async Task FileIsNotLockedBetweenCalls()
    {
        var layoutFile = new FileSystemLayoutFile(_path);
        await layoutFile.TryAppendAsync(Stream(1), await layoutFile.GetEntityTagAsync());

        // Would throw if a file stream was left open.
        await File.WriteAllBytesAsync(_path, [2]);
        File.Delete(_path);
    }

    // Using the layout file with a serializer

    [Fact]
    public async Task SerializerSavesItsLayoutsToTheFile()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));

        Assert.True(serializer.FoundNewLayouts);
        Assert.NotEmpty(await File.ReadAllBytesAsync(_path));
        Assert.Equal(serializer.DescribeKnownLayouts(), "// -------------\n// KNOWN LAYOUTS\n// -------------\n\n".ReplaceLineEndings() +
            BonSerializer.DescribeLayouts(await File.ReadAllBytesAsync(_path)).ReplaceLineEndings() + Environment.NewLine);
    }

    [Fact]
    public async Task SecondSerializerFindsAllLayoutsInTheFile()
    {
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));
        var length = new FileInfo(_path).Length;

        var second = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));

        Assert.False(second.FoundNewLayouts);
        Assert.Equal(length, new FileInfo(_path).Length);
        Assert.Equal(first.LayoutCount, second.LayoutCount);
        Assert.Equal(first.DescribeKnownLayouts(), second.DescribeKnownLayouts());
    }

    [Fact]
    public async Task SerializersSharingAFileCanReadEachOthersMessages()
    {
        var first = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));
        var second = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));

        var bytes = first.Serialize(WithIDog);

        Assert.Equal(WithIDog, second.Deserialize<WithIDog>(bytes));
    }

    [Fact]
    public async Task SerializerLoadsLayoutsThatAnotherWriterAppended()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));
        var layoutCount = serializer.LayoutCount;
        await File.WriteAllBytesAsync(_path, [.. await File.ReadAllBytesAsync(_path), .. GetClassV1Layout(layoutCount + 1)]);

        await serializer.LoadLatestLayoutsAsync();

        Assert.Equal(layoutCount + 1, serializer.LayoutCount);
    }

    [Fact]
    public async Task LatestLayoutsCanBeLoadedByMultipleCallersAtTheSameTime()
    {
        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));
        var layoutCount = serializer.LayoutCount;
        await File.WriteAllBytesAsync(_path, [.. await File.ReadAllBytesAsync(_path), .. GetClassV1Layout(layoutCount + 1)]);

        await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => Task.Run(serializer.LoadLatestLayoutsAsync)));

        Assert.Equal(layoutCount + 1, serializer.LayoutCount);
    }

    [Fact]
    public async Task ReadOnlyLayoutFileWithAllLayoutsWorks()
    {
        await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path));
        var length = new FileInfo(_path).Length;

        var serializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), new FileSystemLayoutFile(_path, readOnly: true));

        Assert.False(serializer.FoundNewLayouts);
        Assert.Equal(length, new FileInfo(_path).Length);
    }

    [Fact]
    public async Task ReadOnlyLayoutFileThatIsMissingLayoutsFails()
    {
        // The file does not exist yet, so the serializer has layouts to save.
        var layoutFile = new FileSystemLayoutFile(_path, readOnly: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile));

        Assert.Equal("This layout file is read only.", exception.Message);
    }
}
