namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class NewLayoutFromStorageTest : StorageTestBase
{
    [Fact]
    public async Task RunAsync()
    {
        var layoutId = BonSerializer.KnownLayouts.Count() + 1;

        // Update the layout file contents. This simulates another process writing a new layout to the storage.
        LayoutFile.Bytes = [.. LayoutFile.Bytes, .. GetClassV1Layout(layoutId)];

        Assert.Throws<LayoutNotFoundException>(
            () => GetSerializationResult(GetClassV1InstanceBytes(layoutId)).DeserializeSlow<ClassV2>());
        await BonSerializer.LoadLatestLayoutsAsync();
        Assert.Equal(ClassV2Instance, GetSerializationResult(GetClassV1InstanceBytes(layoutId)).DeserializeSlow<ClassV2>());
    }
}
