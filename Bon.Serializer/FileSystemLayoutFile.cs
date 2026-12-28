using System.Security.Cryptography;

namespace Bon.Serializer;

/// <summary>
/// Stores the layout file as a file on disk.
/// </summary>
/// <param name="path">Path to the layout file.</param>
/// <param name="readOnly">If true then an exception will be thrown if data needs to be saved to the layout file.</param>
public class FileSystemLayoutFile(string path = "layouts", bool readOnly = false) : ILayoutFile
{
    protected readonly string _path = path;

    public async Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag)
    {
        if (readOnly)
        {
            throw new InvalidOperationException("This layout file is read only.");
        }

        using var fileStream = GetFileStream(forAppending: true);

        if (await GetEntityTag(fileStream).ConfigureAwait(false) != entityTag)
        {
            return null;
        }

        var length = fileStream.Length;
        fileStream.Position = length;

        try
        {
            await stream.CopyToAsync(fileStream).ConfigureAwait(false);
        }
        catch
        {
            // For example because the disk is full. A layout that is only partly written would make the whole file unreadable.
            fileStream.SetLength(length);

            throw;
        }

        fileStream.Position = 0;

        return await GetEntityTag(fileStream).ConfigureAwait(false);
    }

    public async Task<EntityTag> LoadToAsync(Stream stream)
    {
        using var fileStream = GetFileStream(forAppending: false);
        await fileStream.CopyToAsync(stream).ConfigureAwait(false);
        fileStream.Position = 0;

        return await GetEntityTag(fileStream).ConfigureAwait(false);
    }

    public async Task<EntityTag> GetEntityTagAsync()
    {
        using var fileStream = GetFileStream(forAppending: false);

        return await GetEntityTag(fileStream).ConfigureAwait(false);
    }

    private static async Task<EntityTag> GetEntityTag(Stream stream)
    {
        using var sha256 = SHA256.Create();
        var hash = await sha256.ComputeHashAsync(stream).ConfigureAwait(false);

        return new(Convert.ToBase64String(hash));
    }

    /// <summary>
    /// Opens the file.
    /// Multiple readers can have the file open at the same time, but appending requires exclusive access.
    /// </summary>
    protected virtual Stream GetFileStream(bool forAppending)
    {
        if (forAppending)
        {
            // The layouts must be on the disk before a message refers to them. Otherwise a power failure could lose the layouts of a message
            // that is already stored elsewhere. There is no buffer, because after a failed write it would be written again.
            return new FileStream(
                _path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 0, FileOptions.WriteThrough);
        }

        if (!readOnly)
        {
            return new FileStream(_path, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);
        }

        try
        {
            return new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (FileNotFoundException)
        {
            // A missing file is treated as an empty file. A missing folder is not, as that is most likely a mistake in the path.
            return new MemoryStream();
        }
    }
}
