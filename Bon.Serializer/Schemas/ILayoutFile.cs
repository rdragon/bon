namespace Bon.Serializer.Schemas;

/// <summary>
/// The persistent storage of the layout file, which contains all layouts as binary data.
/// </summary>
public interface ILayoutFile
{
    /// <summary>
    /// Appends the data from the provided stream to the layout file if the entity tags match.
    /// Returns the entity tag of the updated layout file or null if the layout file was not updated.
    /// </summary>
    /// <param name="stream">
    /// The stream that contains the data to append.
    /// </param>
    /// <param name="entityTag">
    /// The layout file will only be updated if the entity tag of the layout file matches this entity tag.
    /// </param>
    Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag);

    /// <summary>
    /// Loads the layout file into the provided stream.
    /// Returns the entity tag of the layout file.
    /// </summary>
    Task<EntityTag> LoadToAsync(Stream stream);

    /// <summary>
    /// Returns the entity tag of the layout file.
    /// </summary>
    Task<EntityTag> GetEntityTagAsync();
}
