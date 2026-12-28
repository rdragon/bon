namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class FailedSaveTest
{
    [Fact]
    public async Task ErrorIsReportedAfterThreeAttempts()
    {
        var layoutFile = new RejectingLayoutFile();

        var exception = await Assert.ThrowsAsync<IOException>(() =>
            BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile));

        Assert.Equal("Failed to save the new layouts to the storage.", exception.Message);
        Assert.Equal(3, layoutFile.Attempts);
    }

    /// <summary>
    /// Simulates that another process changes the file right before every attempt to save it.
    /// </summary>
    private sealed class RejectingLayoutFile : InMemoryLayoutFile
    {
        public int Attempts { get; private set; }

        public override Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag)
        {
            Attempts++;

            return Task.FromResult<EntityTag?>(null);
        }
    }
}
