namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class LoadLatestLayoutsTest : StorageTestBase
{
    private readonly RecordingBlob _recordingBlob;
    private readonly BonSerializer _serializer;

    public LoadLatestLayoutsTest()
    {
        _recordingBlob = new RecordingBlob(Blob);
        _serializer = BonSerializer.CreateAsync(new TestBonSerializerContext(), _recordingBlob).Result;
        _recordingBlob.ResetCounts();
    }

    private byte[] NextLayoutBytes() => GetClassV1Layout(_serializer.LayoutCount + 1);

    [Fact]
    public async Task DoesNotDownloadTheBlobWhenTheEntityTagIsUnchanged()
    {
        var layoutCount = _serializer.LayoutCount;

        await _serializer.LoadLatestLayoutsAsync();
        await _serializer.LoadLatestLayoutsAsync();

        Assert.Equal(2, _recordingBlob.EntityTagCount);
        Assert.Equal(0, _recordingBlob.LoadCount);
        Assert.Equal(layoutCount, _serializer.LayoutCount);
    }

    [Fact]
    public async Task DownloadsTheBlobWhenTheEntityTagHasChanged()
    {
        var layoutCount = _serializer.LayoutCount;
        Blob.Bytes = [.. Blob.Bytes, .. NextLayoutBytes()];

        await _serializer.LoadLatestLayoutsAsync();

        Assert.Equal(1, _recordingBlob.LoadCount);
        Assert.Equal(layoutCount + 1, _serializer.LayoutCount);
    }

    [Fact]
    public async Task DoesNotDownloadAgainAfterTheLatestLayoutsWereLoaded()
    {
        Blob.Bytes = [.. Blob.Bytes, .. NextLayoutBytes()];
        await _serializer.LoadLatestLayoutsAsync();

        await _serializer.LoadLatestLayoutsAsync();

        Assert.Equal(1, _recordingBlob.LoadCount);
    }

    [Fact]
    public async Task OnlyReadsTheNewPartOfTheBlobEachTime()
    {
        var layoutCount = _serializer.LayoutCount;

        Blob.Bytes = [.. Blob.Bytes, .. GetClassV1Layout(layoutCount + 1)];
        await _serializer.LoadLatestLayoutsAsync();

        Blob.Bytes = [.. Blob.Bytes, .. GetClassV1Layout(layoutCount + 2)];
        await _serializer.LoadLatestLayoutsAsync();

        // If the blob was read from the start again then the first layout would be added twice and an exception would be thrown.
        Assert.Equal(layoutCount + 2, _serializer.LayoutCount);
        Assert.Equal(2, _recordingBlob.LoadCount);
    }

    [Fact]
    public async Task ConcurrentCallsDownloadTheBlobOnlyOnce()
    {
        var layoutCount = _serializer.LayoutCount;
        Blob.Bytes = [.. Blob.Bytes, .. NextLayoutBytes()];

        var gate = new TaskCompletionSource();
        _recordingBlob.LoadGate = gate.Task;

        // The first call takes the semaphore and waits for the gate inside LoadToAsync.
        // The second call sees the same changed entity tag but has to wait for the semaphore.
        var first = _serializer.LoadLatestLayoutsAsync();
        var second = _serializer.LoadLatestLayoutsAsync();

        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);
        Assert.Equal(2, _recordingBlob.EntityTagCount);
        Assert.Equal(1, _recordingBlob.LoadCount);

        gate.SetResult();
        await Task.WhenAll(first, second);

        // After the semaphore is released, the second call notices that the entity tag was already handled.
        Assert.Equal(1, _recordingBlob.LoadCount);
        Assert.Equal(layoutCount + 1, _serializer.LayoutCount);
    }

    [Fact]
    public async Task ShrunkBlobIsRejected()
    {
        // The entity tag of the fake blob depends on the length of the blob, so shortening the blob changes the entity tag.
        Blob.Bytes = Blob.Bytes[..^1];

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(_serializer.LoadLatestLayoutsAsync);

        Assert.Equal("Blob has decreased in size.", exception.Message);
    }

    [Fact]
    public async Task LayoutCountIsKeptAfterShrunkBlobIsRejected()
    {
        var layoutCount = _serializer.LayoutCount;
        Blob.Bytes = Blob.Bytes[..^1];

        await Assert.ThrowsAsync<InvalidOperationException>(_serializer.LoadLatestLayoutsAsync);

        Assert.Equal(layoutCount, _serializer.LayoutCount);
    }
}
