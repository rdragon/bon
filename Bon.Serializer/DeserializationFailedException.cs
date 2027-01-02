namespace Bon.Serializer;

/// <summary>
/// The data cannot be read. If the data ends too early, an <see cref="EndOfStreamException"/> is thrown instead.
/// </summary>
public class DeserializationFailedException(string? message) : Exception(message) { }
