namespace Bon.Serializer;

/// <summary>
/// The options for writing a single message. These are only used by unit tests.
/// </summary>
internal sealed class WriteOptions
{
    /// <summary>
    /// If false then when serializing a byte, sbyte, short, ushort, int, uint, long or ulong the resulting schema type will
    /// be that of the type that was serialized.
    /// If true then the resulting schema type can be smaller.
    /// For example, if the value fits in a byte, its type doesn't matter, the resulting schema type will be that of a byte.
    /// </summary>
    public bool AllowSchemaTypeOptimization { get; set; } = true;

    /// <summary>
    /// If false then the header is not included in the serialized message.
    /// </summary>
    public bool IncludeHeader { get; set; } = true;
}
