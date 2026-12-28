namespace Bon.Serializer.Test.BonSerialization.Storage;

public sealed class InMemoryLayoutFileTest
{
    /// <summary>
    /// Multiple serializers can use the same layout file at the same time.
    /// </summary>
    [Fact]
    public async Task CanBeUsedInParallel()
    {
        const int ThreadCount = 8;
        const int AppendCount = 200;
        var layoutFile = new InMemoryLayoutFile();

        await Task.WhenAll(Enumerable.Range(1, ThreadCount).Select(id => Task.Run(() => AppendManyTimes(layoutFile, (byte)id, AppendCount))));

        var bytes = await Load(layoutFile);
        Assert.Equal(ThreadCount * AppendCount, bytes.Length);
        Assert.All(Enumerable.Range(1, ThreadCount), id => Assert.Equal(AppendCount, bytes.Count(x => x == id)));
    }

    private static async Task AppendManyTimes(InMemoryLayoutFile layoutFile, byte value, int count)
    {
        while (count > 0)
        {
            var entityTag = await layoutFile.GetEntityTagAsync();
            var bytes = await Load(layoutFile);
            Assert.DoesNotContain((byte)0, bytes);

            if (await layoutFile.TryAppendAsync(new MemoryStream([value]), entityTag) is not null)
            {
                count--;
            }
        }
    }

    private static async Task<byte[]> Load(InMemoryLayoutFile layoutFile)
    {
        var stream = new MemoryStream();
        await layoutFile.LoadToAsync(stream);

        return stream.ToArray();
    }
}
