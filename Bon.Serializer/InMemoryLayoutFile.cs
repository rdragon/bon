namespace Bon.Serializer;

/// <summary>
/// Keeps the layout file in memory. Can be used by multiple serializers at the same time.
/// </summary>
public class InMemoryLayoutFile : ILayoutFile
{
    /// <summary>
    /// Is also used as the lock.
    /// </summary>
    protected readonly MemoryStream _stream = new();

    public virtual Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag)
    {
        lock (_stream)
        {
            if (entityTag != GetEntityTagNow())
            {
                return Task.FromResult<EntityTag?>(null);
            }

            _stream.Position = _stream.Length;
            stream.CopyTo(_stream);

            return Task.FromResult<EntityTag?>(GetEntityTagNow());
        }
    }

    public Task<EntityTag> LoadToAsync(Stream stream)
    {
        lock (_stream)
        {
            _stream.WriteTo(stream);

            return GetEntityTagAsync();
        }
    }

    public Task<EntityTag> GetEntityTagAsync() => Task.FromResult(GetEntityTagNow());

    public EntityTag GetEntityTagNow() => new(_stream.Length.ToString());
}
