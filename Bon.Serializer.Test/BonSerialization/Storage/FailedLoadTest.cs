namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class FailedLoadTest : StorageTestBase
{
    [Fact]
    public async Task StoreIsRolledBackAfterFailedLoad()
    {
        var layoutCount = BonSerializer.LayoutCount;
        var validId = layoutCount + 1;
        var invalidId = layoutCount + 5;

        // Simulates another process writing a valid layout followed by a corrupt one.
        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. GetClassV1Layout(validId), .. GetClassV1Layout(invalidId)];

        var first = await Assert.ThrowsAsync<DeserializationFailedException>(BonSerializer.LoadLatestLayoutsAsync);
        Assert.Equal(layoutCount, BonSerializer.LayoutCount);

        // The same error is reported again, instead of a misleading error about the layout that was already added.
        var second = await Assert.ThrowsAsync<DeserializationFailedException>(BonSerializer.LoadLatestLayoutsAsync);
        Assert.Equal(first.Message, second.Message);
        Assert.Contains($"Unexpected layout ID {invalidId}", second.Message);
        Assert.Equal(layoutCount, BonSerializer.LayoutCount);
    }

    [Fact]
    public async Task LoadSucceedsAfterCorruptDataIsRepaired()
    {
        var layoutCount = BonSerializer.LayoutCount;
        var validId = layoutCount + 1;
        var originalBytes = LayoutFile.Bytes;

        LayoutFile.Bytes = [.. originalBytes, .. GetClassV1Layout(validId), .. GetClassV1Layout(layoutCount + 5)];
        await Assert.ThrowsAsync<DeserializationFailedException>(BonSerializer.LoadLatestLayoutsAsync);

        LayoutFile.Bytes = [.. originalBytes, .. GetClassV1Layout(validId), .. GetClassV1Layout(validId + 1)];
        await BonSerializer.LoadLatestLayoutsAsync();
        Assert.Equal(layoutCount + 2, BonSerializer.LayoutCount);
    }
}
