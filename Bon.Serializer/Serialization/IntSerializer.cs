namespace Bon.Serializer.Serialization;

// This class is directly used by the source generated code.
public static class IntSerializer
{
    /// <summary>
    /// Writes a value to the stream using 1, 2, 3, or 5 bytes.
    /// Negative values are allowed, but always take up 5 bytes.
    /// Use <see cref="WholeNumberSerializer.WriteSigned"/> if you expect negative values.
    /// </summary>
    public static void Write(BonWriter writer, int value) => WholeNumberSerializer.Write(writer, (uint)value);

    public static int? Read(BonReader reader) => (int?)WholeNumberSerializer.Read(reader);

    /// <summary>
    /// Reads the element count of an array or dictionary and validates it.
    /// Returns null if the collection itself is null.
    /// Every serialized element takes up at least one byte, so if the collections together have more elements than there are bytes, then
    /// the data is corrupt or malicious. Rejecting it prevents huge allocations based on a small message.
    /// The number of bytes can only be determined for seekable streams, for other streams only negative counts are rejected.
    /// </summary>
    /// <exception cref="DeserializationFailedException">The count is negative.</exception>
    /// <exception cref="EndOfStreamException">The collections have more elements than there are bytes.</exception>
    public static int? ReadCount(BonReader reader)
    {
        if (Read(reader) is not int count)
        {
            return null;
        }

        CheckCount(reader, count);

        return count;
    }

    /// <summary>
    /// Validates an element count that has already been read, see <see cref="ReadCount"/>.
    /// </summary>
    /// <inheritdoc cref="ReadCount" path="/exception"/>
    internal static void CheckCount(BonReader reader, int count)
    {
        if (count < 0)
        {
            throw new DeserializationFailedException($"Invalid element count {count}.");
        }

        if (!reader.TryClaimElements(count))
        {
            // The same exception that is thrown when the data is truncated while reading the elements.
            throw new EndOfStreamException($"There are not enough bytes for a collection with {count} elements.");
        }
    }

    public static void WriteNull(BonWriter writer) => writer.Write(NativeSerializer.NULL);
}
