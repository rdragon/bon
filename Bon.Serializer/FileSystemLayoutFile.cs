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

        if (GetEntityTag(ReadAllBytes(fileStream)) != entityTag)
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

        return GetEntityTag(ReadAllBytes(fileStream));
    }

    public async Task<EntityTag> LoadToAsync(Stream stream)
    {
        using var fileStream = GetFileStream(forAppending: false);
        var bytes = ReadAllBytes(fileStream);
        await stream.WriteAsync(bytes).ConfigureAwait(false);

        return GetEntityTag(bytes);
    }

    public Task<EntityTag> GetEntityTagAsync()
    {
        using var fileStream = GetFileStream(forAppending: false);

        return Task.FromResult(GetEntityTag(ReadAllBytes(fileStream)));
    }

    // The hash of a stream would take a few milliseconds longer the first time, because .NET does more work to prepare it.
    private static EntityTag GetEntityTag(byte[] bytes) => new(Convert.ToBase64String(SHA256.HashData(bytes)));

    /// <summary>
    /// Reads the file synchronously. A layout file is small, so this only takes a moment, just like opening it.
    /// Reading it asynchronously would make creating a serializer about 10 ms slower, because the JIT compiler then has to compile
    /// a lot more code.
    /// </summary>
    private static byte[] ReadAllBytes(Stream stream)
    {
        var memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);

        return memoryStream.ToArray();
    }

    /// <summary>
    /// Opens the file.
    /// Multiple readers can have the file open at the same time, but appending requires exclusive access.
    /// The stream is read synchronously.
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
