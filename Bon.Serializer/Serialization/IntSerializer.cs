namespace Bon.Serializer.Serialization;

// This class is directly used by the source generated code.
public static class IntSerializer
{
    /// <summary>
    /// Writes a value to the stream using 1, 2, 3, or 5 bytes.
    /// Negative values are allowed, but always take up 5 bytes.
    /// Use <see cref="WholeNumberSerializer.WriteSigned"/> if you expect negative values.
    /// </summary>
    public static void Write(BinaryWriter writer, int? value) => WholeNumberSerializer.Write(writer, (uint?)value);

    public static int? Read(BinaryReader reader) => (int?)WholeNumberSerializer.Read(reader);

    /// <summary>
    /// Reads the element count of an array or dictionary and validates it.
    /// Returns null if the collection itself is null.
    /// Every serialized element takes up at least one byte, so a count that is larger than the number of remaining bytes can
    /// only come from corrupt or malicious data. Rejecting it prevents huge allocations based on a few bytes of input.
    /// The remaining bytes can only be determined for seekable streams, for other streams only negative counts are rejected.
    /// </summary>
    /// <exception cref="DeserializationFailedException">The count is negative.</exception>
    /// <exception cref="EndOfStreamException">The count is larger than the number of remaining bytes.</exception>
    public static int? ReadCount(BinaryReader reader)
    {
        if (Read(reader) is not int count)
        {
            return null;
        }

        var stream = reader.BaseStream;

        if (count < 0)
        {
            throw new DeserializationFailedException($"Invalid element count {count}.");
        }

        if (stream.CanSeek && count > stream.Length - stream.Position)
        {
            // The same exception that is thrown when the data is truncated while reading the elements.
            throw new EndOfStreamException($"The element count {count} is larger than the number of remaining bytes.");
        }

        return count;
    }

    public static void WriteNull(BinaryWriter writer) => writer.Write(NativeWriter.NULL);
}
