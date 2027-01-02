namespace Bon.Serializer;

/// <summary>
/// The data refers to a layout that the serializer does not know. Perhaps another application has added it to the layout file.
/// Call <see cref="BonSerializer.LoadLatestLayoutsAsync"/> and try again. If the data comes from a stream, first restore its position.
/// This does not help for a serializer without a layout file, which can only read messages that contain the layouts.
/// </summary>
public sealed class LayoutNotFoundException(int layoutId) : DeserializationFailedException($"No layout with ID {layoutId} found.")
{
    public int LayoutId { get; } = layoutId;
}
