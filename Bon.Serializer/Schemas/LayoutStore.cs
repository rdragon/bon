namespace Bon.Serializer.Schemas;

/// <summary>
/// Keeps track of all known <see cref="Layout"/> instances.
/// </summary>
internal sealed class LayoutStore
{
    private static readonly SchemaType[] CustomSchemaTypes = [SchemaType.Record, SchemaType.NullableRecord, SchemaType.Union];

    /// <summary>
    /// The layouts that are known.
    /// At index <c>i</c> the layout with ID <c>i + 1</c> is stored.
    /// The array is never modified but replaced as a whole, so that other threads can use it at the same time.
    /// </summary>
    private Layout[] _layouts = [];

    /// <summary>
    /// Contains for each layout a schema for each of the <see cref="CustomSchemaTypes"/>, so that no schema has to be created for every
    /// message. This array is also replaced as a whole.
    /// </summary>
    private Schema[][] _schemas = [];

    /// <summary>
    /// Adds the provided layouts to the store. Their IDs must follow the IDs of the layouts that are already in the store.
    /// </summary>
    public void AddLayouts(IReadOnlyList<Layout> layouts)
    {
        // The schemas come first, so that other threads can read messages with every layout that is included in the count.
        _schemas = [.. _schemas, .. layouts.Select(CreateSchemas)];
        _layouts = [.. _layouts, .. layouts];
    }

    private static Schema[] CreateSchemas(Layout layout) =>
        [.. CustomSchemaTypes.Select(schemaType => Schema.Create(schemaType, null, layout.Id, layout.Members))];

    /// <summary>
    /// Returns the schema with the members of the provided layout.
    /// </summary>
    /// <param name="schemaType">One of the <see cref="CustomSchemaTypes"/>.</param>
    /// <exception cref="LayoutNotFoundException">The layout is not in the store.</exception>
    public Schema GetSchema(SchemaType schemaType, int layoutId)
    {
        var schemas = _schemas;

        return layoutId >= 1 && layoutId <= schemas.Length ? schemas[layoutId - 1][schemaType - CustomSchemaTypes[0]] :
            throw new LayoutNotFoundException(layoutId);
    }

    public IReadOnlyList<Layout> Layouts => _layouts;

    public int Count => _layouts.Length;

    /// <summary>
    /// Removes all layouts from the store.
    /// </summary>
    public void Clear()
    {
        _layouts = [];
        _schemas = [];
    }
}
