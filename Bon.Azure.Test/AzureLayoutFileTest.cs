using System.Globalization;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Bon.Serializer;
using Bon.Serializer.Schemas;

namespace Bon.Azure.Test;

public sealed class AzureLayoutFileTest(Azurite azurite) : IClassFixture<Azurite>
{
    /// <summary>
    /// Every test has its own folder, so the tests do not see each other's blobs.
    /// </summary>
    private readonly string _folder = $"{Guid.NewGuid():N}/app";

    private AzureLayoutFile CreateFile() => new(azurite.ConnectionString, Azurite.Container, _folder);

    private static async Task<(byte[] Bytes, EntityTag EntityTag)> LoadAsync(AzureLayoutFile file)
    {
        var stream = new MemoryStream();
        var entityTag = await file.LoadToAsync(stream);

        return (stream.ToArray(), entityTag);
    }

    private static Task<EntityTag?> AppendAsync(AzureLayoutFile file, EntityTag entityTag, params byte[] bytes) =>
        file.TryAppendAsync(new MemoryStream(bytes), entityTag);

    [Fact]
    public async Task MissingBlobIsEmpty()
    {
        var (bytes, entityTag) = await LoadAsync(CreateFile());

        Assert.Empty(bytes);
        Assert.Equal(entityTag, await CreateFile().GetEntityTagAsync());
    }

    [Fact]
    public async Task EntityTagOfMissingBlobCanBeUsedToAppend()
    {
        var file = CreateFile();

        Assert.NotNull(await AppendAsync(file, await file.GetEntityTagAsync(), 1, 2));
        Assert.Equal([1, 2], (await LoadAsync(file)).Bytes);
    }

    [Fact]
    public async Task AppendsToTheEnd()
    {
        var file = CreateFile();
        var first = await AppendAsync(file, await file.GetEntityTagAsync(), 1, 2);
        var second = await AppendAsync(file, first!.Value, 3);

        Assert.NotEqual(first, second);
        Assert.Equal([1, 2, 3], (await LoadAsync(file)).Bytes);
    }

    [Fact]
    public async Task AllMethodsReturnTheSameEntityTag()
    {
        var file = CreateFile();
        var entityTag = await AppendAsync(file, await file.GetEntityTagAsync(), 1);

        Assert.Equal(entityTag, await file.GetEntityTagAsync());
        Assert.Equal(entityTag, (await LoadAsync(file)).EntityTag);
    }

    [Fact]
    public async Task DoesNotAppendIfTheBlobHasChanged()
    {
        var file = CreateFile();
        var entityTag = await file.GetEntityTagAsync();
        await AppendAsync(CreateFile(), entityTag, 1);

        Assert.Null(await AppendAsync(file, entityTag, 2));
        Assert.Equal([1], (await LoadAsync(file)).Bytes);
    }

    [Fact]
    public Task DoesNotAppendWithoutEntityTag() =>
        Assert.ThrowsAsync<ArgumentException>(() => AppendAsync(CreateFile(), default, 1));

    [Fact]
    public async Task OnlyOneOfSimultaneousAppendsSucceeds()
    {
        var entityTag = await CreateFile().GetEntityTagAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => AppendAsync(CreateFile(), entityTag, (byte)i))));

        Assert.Single(results, result => result is not null);
        Assert.Single((await LoadAsync(CreateFile())).Bytes);
    }

    [Fact]
    public async Task MissingBlobCanBeUsedByMultipleCallersAtTheSameTime()
    {
        var entityTags = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
            i % 2 == 0 ? await CreateFile().GetEntityTagAsync() : (await LoadAsync(CreateFile())).EntityTag)));

        Assert.Single(entityTags.Distinct());
    }

    [Fact]
    public async Task MissingContainerFails()
    {
        var file = new AzureLayoutFile(azurite.ConnectionString, "missing", _folder);

        Assert.Equal(404, (await Assert.ThrowsAsync<RequestFailedException>(() => LoadAsync(file))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<RequestFailedException>(file.GetEntityTagAsync)).Status);
    }

    // The history

    [Fact]
    public async Task EveryUpdateSavesACopy()
    {
        var file = CreateFile();
        var entityTag = await AppendAsync(file, await file.GetEntityTagAsync(), 1, 2);
        await AppendAsync(file, entityTag!.Value, 3);

        Assert.Equal([[1, 2], [1, 2, 3]], await GetCopiesAsync());
    }

    [Fact]
    public async Task UpdateThatFailsSavesNoCopy()
    {
        var file = CreateFile();
        var entityTag = await file.GetEntityTagAsync();
        await AppendAsync(file, entityTag, 1);
        await AppendAsync(file, entityTag, 2);

        Assert.Equal([[1]], await GetCopiesAsync());
    }

    [Fact]
    public async Task NameOfCopyDoesNotDependOnTheCulture()
    {
        // This culture has another calendar, in which 2027 is the year 2570.
        CultureInfo.CurrentCulture = new("th-TH");
        var before = DateTime.UtcNow;
        var file = CreateFile();
        await AppendAsync(file, await file.GetEntityTagAsync(), 1);

        var container = new BlobContainerClient(azurite.ConnectionString, Azurite.Container);
        var blob = Assert.Single(container.GetBlobs(new() { Prefix = _folder + "/history/" }));
        var time = DateTime.ParseExact(
            blob.Name[(_folder + "/history/").Length..], "yyyy/yyyyMMdd_HHmmss_ffffff", CultureInfo.InvariantCulture);

        // The name contains microseconds, so it can be slightly earlier than the exact time.
        Assert.InRange(time, before.AddMilliseconds(-1), DateTime.UtcNow);
    }

    /// <summary>
    /// The copy is a new blob, which needs another permission than adding to an existing blob.
    /// </summary>
    [Fact]
    public async Task UpdateSucceedsIfTheCopyFails()
    {
        await CreateFile().GetEntityTagAsync();
        var file = CreateFileWithSas(BlobContainerSasPermissions.Read | BlobContainerSasPermissions.Add);

        var entityTag = await AppendAsync(file, await file.GetEntityTagAsync(), 1);

        Assert.NotNull(entityTag);
        Assert.Equal(entityTag, await file.GetEntityTagAsync());
        Assert.Equal([1], (await LoadAsync(file)).Bytes);
        Assert.Empty(await GetCopiesAsync());
    }

    [Fact]
    public async Task ConnectionStringCanContainASharedAccessSignature()
    {
        var file = CreateFileWithSas(
            BlobContainerSasPermissions.Read | BlobContainerSasPermissions.Add | BlobContainerSasPermissions.Create);

        await AppendAsync(file, await file.GetEntityTagAsync(), 1);

        Assert.Equal([1], (await LoadAsync(file)).Bytes);
        Assert.Equal([[1]], await GetCopiesAsync());
    }

    private AzureLayoutFile CreateFileWithSas(BlobContainerSasPermissions permissions)
    {
        var client = new BlobServiceClient(azurite.ConnectionString);
        var signature = client.GetBlobContainerClient(Azurite.Container).GenerateSasUri(permissions, DateTimeOffset.UtcNow.AddHours(1)).Query;

        return new($"BlobEndpoint={client.Uri};SharedAccessSignature={signature.TrimStart('?')}", Azurite.Container, _folder);
    }

    /// <summary>
    /// Returns the contents of the copies, the oldest first.
    /// </summary>
    private async Task<List<byte[]>> GetCopiesAsync()
    {
        var container = new BlobContainerClient(azurite.ConnectionString, Azurite.Container);
        var copies = new List<byte[]>();

        // The blobs are sorted by name, which contains the time.
        foreach (var blob in container.GetBlobs(new() { Prefix = _folder + "/history/" }))
        {
            copies.Add((await container.GetBlobClient(blob.Name).DownloadContentAsync()).Value.Content.ToArray());
        }

        return copies;
    }

    // Serializers that share the layout file

    private Task<BonSerializer> CreateSerializerAsync(BonSerializerOptions? options = null) =>
        BonSerializer.CreateAsync(new TestContext(), CreateFile(), options);

    [Fact]
    public async Task SecondSerializerFindsAllLayouts()
    {
        var first = await CreateSerializerAsync();
        var second = await CreateSerializerAsync();

        Assert.True(first.FoundNewLayouts);
        Assert.False(second.FoundNewLayouts);
        Assert.Equal(Value, second.Deserialize<WithGuid>(first.Serialize(Value)));
    }

    [Fact]
    public async Task SerializersCanStartAtTheSameTime()
    {
        var serializers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => CreateSerializerAsync())));

        Assert.Single(serializers.Select(serializer => serializer.LayoutCount).Distinct());
        Assert.Single(await GetCopiesAsync());
        Assert.All(serializers, serializer => Assert.Equal(Value, serializer.Deserialize<WithGuid>(serializers[0].Serialize(Value))));
    }

    [Fact]
    public async Task LayoutsOfAnotherSerializerCanBeLoaded()
    {
        var reader = await CreateSerializerAsync();
        // This option gives the type another layout.
        var writer = await CreateSerializerAsync(new() { WriteGuidAsByteArray = true });
        var message = writer.Serialize(Value);

        Assert.Throws<InvalidOperationException>(() => reader.Deserialize<WithGuid>(message));
        await reader.LoadLatestLayoutsAsync();
        Assert.Equal(Value, reader.Deserialize<WithGuid>(message));
    }

    private static WithGuid Value { get; } = new(new Guid("5c130f47-a66b-4f3b-8a73-2a9e0732298d"));
}

[BonObject]
public sealed record WithGuid([property: BonMember(1)] Guid Id);

[BonSerializerContext]
public sealed partial class TestContext : IBonSerializerContext;
