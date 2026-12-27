namespace Bon.Serializer.Schemas;

/// <summary>
/// Also known as ETag.
/// The entity tag ensures (among other things) that no duplicate layouts are saved to the layout file when
/// multiple clients are updating the layout file at the same time.
/// You can think of the entity tag as a version number.
/// If the data changes, the entity tag changes as well.
/// </summary>
public readonly record struct EntityTag(string? Value);
