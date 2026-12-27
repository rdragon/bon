namespace Bon.Serializer.Test.BonSerialization.Storage;

public class UpdateStorageTest : BonSerializerTestBase
{
    [Fact]
    public void WrittenToStorageDuringStartup()
    {
        // We check whether any layouts were saved to the layout file during the creation of BonSerializer.
        Assert.True(BonSerializer.FoundNewLayouts);
        Assert.NotEmpty(LayoutFile.Bytes);
    }

    [Fact]
    public async Task AllLayoutsWereWrittenToStorageAsync()
    {
        // During the creation of BonSerializer all layouts should have been written to LayoutFile.
        // We now create a new serializer and check whether no new layouts are written to LayoutFile.
        var expected = LayoutFile.Bytes.Length;
        var secondSerializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), LayoutFile);
        Assert.Equal(expected, LayoutFile.Bytes.Length);
        Assert.False(secondSerializer.FoundNewLayouts);
    }

    [Fact]
    public async Task CompareSerializersAsync()
    {
        // If we create a new serializer that now uses the updated layout file, it should be identical to the original one.
        var secondSerializer = await BonSerializer.CreateAsync(new TestBonSerializerContext(), LayoutFile);
        Assert.Equal(BonSerializer.DescribeKnownLayouts(), secondSerializer.DescribeKnownLayouts());
        Assert.Equal(BonSerializer.DescribeKnownSchemas(), secondSerializer.DescribeKnownSchemas());
    }
}
