using System.Globalization;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Blobs.Specialized;
using Bon.Serializer.Schemas;

namespace Bon.Azure;

public sealed class AzureLayoutFile(string connectionString, string container, string folder) : ILayoutFile
{
    public async Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag)
    {
        var client = GetAppendBlobClient();

        if (entityTag.Value is null)
        {
            throw new ArgumentException("Invalid entity tag.", nameof(entityTag));
        }

        var conditions = new AppendBlobRequestConditions
        {
            IfMatch = new ETag(entityTag.Value),
        };

        var options = new AppendBlobAppendBlockOptions
        {
            Conditions = conditions,
        };

        try
        {
            var response = await client.AppendBlockAsync(stream, options).ConfigureAwait(false);
            await TryCreateHistoryBlobAsync().ConfigureAwait(false);

            return GetEntityTag(response.GetRawResponse());
        }
        catch (RequestFailedException exception) when (exception.Status == 412)
        {
            return null;
        }
    }

    public async Task<EntityTag> LoadToAsync(Stream stream)
    {
        var client = GetAppendBlobClient();

        if (!await client.ExistsAsync().ConfigureAwait(false))
        {
            await client.CreateIfNotExistsAsync().ConfigureAwait(false);
        }

        var response = await client.DownloadToAsync(stream).ConfigureAwait(false);

        return GetEntityTag(response);
    }

    public async Task<EntityTag> GetEntityTagAsync()
    {
        var client = GetAppendBlobClient();

        var response = await client.ExistsAsync().ConfigureAwait(false);

        if (!response.Value)
        {
            // This returns null if another process has just created the blob, so the entity tag is requested separately.
            await client.CreateIfNotExistsAsync().ConfigureAwait(false);
            response = await client.ExistsAsync().ConfigureAwait(false);
        }

        return GetEntityTag(response.GetRawResponse());
    }

    /// <summary>
    /// Saves a copy of the blob.
    /// A failure is ignored, because the layouts have already been saved and the next copy will contain them as well.
    /// An exception would prevent the application from starting because of a missing backup. It would also be thrown only once: after a
    /// restart there are no new layouts, so no copy is attempted. The Azure client already retries temporary errors.
    /// </summary>
    private async Task TryCreateHistoryBlobAsync()
    {
        var sourceBlob = GetAppendBlobClient();
        var targetBlob = GetHistoryBlobClient();

        try
        {
            await targetBlob.StartCopyFromUriAsync(sourceBlob.Uri).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Ignored, see the summary.
        }
    }

    private AppendBlobClient GetAppendBlobClient() => new(connectionString, container, folder + "/main");

    private BlobClient GetHistoryBlobClient()
    {
        var now = DateTime.UtcNow;
        var name = string.Create(CultureInfo.InvariantCulture, $"{folder}/history/{now:yyyy}/{now:yyyyMMdd_HHmmss_ffffff}");

        return new(connectionString, container, name);
    }

    private static EntityTag GetEntityTag(Response response) =>
        new(response.Headers.ETag?.ToString() ?? throw new InvalidOperationException("No entity tag in response."));
}
