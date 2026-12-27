namespace Bon.Serializer.Schemas;

/// <summary>
/// Persistent storage for the layouts.
/// The layouts are loaded from and saved to the provided layout file.
/// </summary>
/// <param name="layoutFile">The layout file to load the layouts from and save the layouts to.</param>
internal sealed class LayoutFileConnection(ILayoutFile layoutFile, LayoutStore layoutStore)
{
    /// <summary>
    /// The entity tag of the data that was loaded from the storage.
    /// </summary>
    private EntityTag _entityTag;

    /// <summary>
    /// The number of bytes that have been read from the layout file.
    /// </summary>
    private long _bytesRead;

    private readonly SemaphoreSlim _semaphore = new(1, 1);

    /// <summary>
    /// Appends the provided layouts to the layout file if the entity tags match.
    /// Returns true if the layouts were appended to the layout file.
    /// </summary>
    public async Task<bool> TrySaveAsync(IEnumerable<Layout> layouts)
    {
        var stream = WriteToStream(layouts);
        var maybe = await layoutFile.TryAppendAsync(stream, _entityTag).ConfigureAwait(false);

        if (maybe is { } entityTag)
        {
            _entityTag = entityTag;
            _bytesRead += stream.Length;
            return true;
        }

        return false;
    }

    private static MemoryStream WriteToStream(IEnumerable<Layout> layouts)
    {
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        var layoutWriter = new LayoutWriter(writer);
        var timestamp = (ulong?)DateTimeOffset.UtcNow.Ticks;

        foreach (var layout in layouts)
        {
            WholeNumberSerializer.Write(writer, timestamp);
            timestamp = null;
            layoutWriter.Write(layout);
        }

        stream.Position = 0;

        return stream;
    }

    /// <summary>
    /// Loads the layouts from the layout file and updates the entity tag and the number of bytes read.
    /// The layouts are added to the layout store only if all of them could be read, so that a failure leaves
    /// the store consistent with the number of bytes read.
    /// Keeps track of the number of bytes read, so that the next time the reading
    /// can be resumed at the correct position.
    /// However, each time this method is called, the complete layout file contents are downloaded again.
    /// </summary>
    public async Task LoadLayoutsAsync()
    {
        var stream = new MemoryStream();
        var entityTag = await layoutFile.LoadToAsync(stream).ConfigureAwait(false);

        if (stream.Length < _bytesRead)
        {
            throw new InvalidOperationException("The layout file has decreased in size.");
        }

        stream.Position = _bytesRead;
        var reader = new BinaryReader(stream);
        var layoutReader = new LayoutReader(layoutStore, reader, true);
        layoutReader.ReadManyLayouts();
        _entityTag = entityTag;
        _bytesRead = stream.Length;
    }

    /// <summary>
    /// Obtains the entity tag of the layout file and calls <see cref="LoadLayoutsAsync"/> if the entity tag has changed.
    /// A semaphore is used to prevent multiple threads from loading the layouts at the same time.
    /// </summary>
    public async Task LoadLatestLayoutsAsync()
    {
        var entityTag = await layoutFile.GetEntityTagAsync().ConfigureAwait(false);

        if (entityTag == _entityTag)
        {
            return;
        }

        await _semaphore.WaitAsync().ConfigureAwait(false);

        try
        {
            if (entityTag == _entityTag)
            {
                return;
            }

            await LoadLayoutsAsync().ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public void Clear()
    {
        _entityTag = default;
        _bytesRead = 0;
    }
}
