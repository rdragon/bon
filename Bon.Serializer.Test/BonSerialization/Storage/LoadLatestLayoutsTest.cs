namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class LoadLatestLayoutsTest : StorageTestBase
{
    private readonly RecordingLayoutFile _recordingLayoutFile;
    private readonly BonSerializer _serializer;

    public LoadLatestLayoutsTest()
    {
        _recordingLayoutFile = new RecordingLayoutFile(LayoutFile);
        _serializer = BonSerializer.CreateAsync(new TestBonSerializerContext(), _recordingLayoutFile).Result;
        _recordingLayoutFile.ResetCounts();
    }

    private byte[] NextLayoutBytes() => GetClassV1Layout(_serializer.LayoutCount + 1);

    [Fact]
    public async Task DoesNotDownloadTheLayoutFileWhenTheEntityTagIsUnchanged()
    {
        var layoutCount = _serializer.LayoutCount;

        await _serializer.LoadLatestLayoutsAsync();
        await _serializer.LoadLatestLayoutsAsync();

        Assert.Equal(2, _recordingLayoutFile.EntityTagCount);
        Assert.Equal(0, _recordingLayoutFile.LoadCount);
        Assert.Equal(layoutCount, _serializer.LayoutCount);
    }

    [Fact]
    public async Task DownloadsTheLayoutFileWhenTheEntityTagHasChanged()
    {
        var layoutCount = _serializer.LayoutCount;
        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. NextLayoutBytes()];

        await _serializer.LoadLatestLayoutsAsync();

        Assert.Equal(1, _recordingLayoutFile.LoadCount);
        Assert.Equal(layoutCount + 1, _serializer.LayoutCount);
    }

    [Fact]
    public async Task LayoutThatIsNotUsedByATypeIsDescribedWithoutTypeNames()
    {
        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. NextLayoutBytes()];
        await _serializer.LoadLatestLayoutsAsync();

        var text = _serializer.DescribeKnownLayouts().ReplaceLineEndings("\n");

        Assert.Contains($");\n\nclass Layout_{_serializer.LayoutCount}(\n", text);
    }

    [Fact]
    public async Task DoesNotDownloadAgainAfterTheLatestLayoutsWereLoaded()
    {
        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. NextLayoutBytes()];
        await _serializer.LoadLatestLayoutsAsync();

        await _serializer.LoadLatestLayoutsAsync();

        Assert.Equal(1, _recordingLayoutFile.LoadCount);
    }

    [Fact]
    public async Task OnlyReadsTheNewPartOfTheLayoutFileEachTime()
    {
        var layoutCount = _serializer.LayoutCount;

        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. GetClassV1Layout(layoutCount + 1)];
        await _serializer.LoadLatestLayoutsAsync();

        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. GetClassV1Layout(layoutCount + 2)];
        await _serializer.LoadLatestLayoutsAsync();

        // If the layout file was read from the start again then the first layout would be added twice and an exception would be thrown.
        Assert.Equal(layoutCount + 2, _serializer.LayoutCount);
        Assert.Equal(2, _recordingLayoutFile.LoadCount);
    }

    [Fact]
    public async Task ConcurrentCallsDownloadTheLayoutFileOnlyOnce()
    {
        var layoutCount = _serializer.LayoutCount;
        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. NextLayoutBytes()];

        var gate = new TaskCompletionSource();
        _recordingLayoutFile.LoadGate = gate.Task;

        // The first call takes the semaphore and waits for the gate inside LoadToAsync.
        // The second call sees the same changed entity tag but has to wait for the semaphore.
        var first = _serializer.LoadLatestLayoutsAsync();
        var second = _serializer.LoadLatestLayoutsAsync();

        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);
        Assert.Equal(2, _recordingLayoutFile.EntityTagCount);
        Assert.Equal(1, _recordingLayoutFile.LoadCount);

        gate.SetResult();
        await Task.WhenAll(first, second);

        // After the semaphore is released, the second call notices that the entity tag was already handled.
        Assert.Equal(1, _recordingLayoutFile.LoadCount);
        Assert.Equal(layoutCount + 1, _serializer.LayoutCount);
    }

    [Fact]
    public async Task ShrunkLayoutFileIsRejected()
    {
        // The entity tag of the fake layout file depends on the length of the layout file, so shortening the layout file changes the entity tag.
        LayoutFile.Bytes = LayoutFile.Bytes[..^1];

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(_serializer.LoadLatestLayoutsAsync);

        Assert.Equal("The layout file has decreased in size.", exception.Message);
    }

    [Fact]
    public async Task LayoutCountIsKeptAfterShrunkLayoutFileIsRejected()
    {
        var layoutCount = _serializer.LayoutCount;
        LayoutFile.Bytes = LayoutFile.Bytes[..^1];

        await Assert.ThrowsAsync<InvalidOperationException>(_serializer.LoadLatestLayoutsAsync);

        Assert.Equal(layoutCount, _serializer.LayoutCount);
    }
}
