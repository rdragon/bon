namespace Bon.Serializer.Schemas;

/// <summary>
/// Keeps track of all known <see cref="Layout"/> instances.
/// </summary>
internal sealed class LayoutStore
{
    /// <summary>
    /// The layouts that are known.
    /// At index <c>i</c> the layout with ID <c>i + 1</c> is stored.
    /// The array is never modified but replaced as a whole, so that other threads can use it at the same time.
    /// </summary>
    private Layout[] _layouts = [];

    /// <summary>
    /// Adds the provided layouts to the store. Their IDs must follow the IDs of the layouts that are already in the store.
    /// </summary>
    public void AddLayouts(IEnumerable<Layout> layouts) => _layouts = [.. _layouts, .. layouts];

    public Layout GetLayout(int layoutId)
    {
        var layouts = _layouts;

        return layoutId >= 1 && layoutId <= layouts.Length ? layouts[layoutId - 1] :
            throw new InvalidOperationException($"No layout with ID {layoutId} found.");
    }

    public IReadOnlyList<Layout> Layouts => _layouts;

    public int Count => _layouts.Length;

    /// <summary>
    /// Removes all layouts from the store.
    /// </summary>
    public void Clear() => _layouts = [];
}
