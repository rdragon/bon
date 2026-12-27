namespace Bon.Serializer.Test;

/// <summary>
/// Wraps a layout file to count the calls and, optionally, to pause <see cref="LoadToAsync"/> until the test lets it continue.
/// </summary>
public sealed class RecordingLayoutFile(ILayoutFile inner) : ILayoutFile
{
    public int LoadCount { get; private set; }
    public int EntityTagCount { get; private set; }
    public int AppendCount { get; private set; }

    /// <summary>
    /// If set, <see cref="LoadToAsync"/> does not continue until this task is completed.
    /// </summary>
    public Task? LoadGate { get; set; }

    public void ResetCounts()
    {
        LoadCount = 0;
        EntityTagCount = 0;
        AppendCount = 0;
    }

    public Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag)
    {
        AppendCount++;

        return inner.TryAppendAsync(stream, entityTag);
    }

    public async Task<EntityTag> LoadToAsync(Stream stream)
    {
        LoadCount++;

        if (LoadGate is { } gate)
        {
            await gate.ConfigureAwait(false);
        }

        return await inner.LoadToAsync(stream).ConfigureAwait(false);
    }

    public Task<EntityTag> GetEntityTagAsync()
    {
        EntityTagCount++;

        return inner.GetEntityTagAsync();
    }
}
