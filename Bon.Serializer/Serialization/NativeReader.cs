namespace Bon.Serializer.Serialization;

public static class NativeReader
{
    public static string? ReadString(BinaryReader reader) => reader.ReadByte() == NativeWriter.NULL ? null : reader.ReadString();

    public static bool? ReadBool(BinaryReader reader)
    {
        return reader.ReadByte() switch
        {
            0 => false,
            1 => true,
            _ => null,
        };
    }

    public static decimal? ReadDecimal(BinaryReader reader) => reader.ReadByte() == NativeWriter.NULL ? null : reader.ReadDecimal();

    /// <summary>
    /// Reads exactly <paramref name="count"/> bytes.
    /// Unlike <see cref="BinaryReader.ReadBytes"/> this method throws if the stream ends early.
    /// </summary>
    public static byte[] ReadBytes(BinaryReader reader, int count)
    {
        var bytes = reader.ReadBytes(count);

        if (bytes.Length != count)
        {
            throw new EndOfStreamException("Unable to read beyond the end of the stream.");
        }

        return bytes;
    }

    public static Guid? ReadGuid(BinaryReader reader) => CollectionDeserializer.ReadByteArray(reader)?.ToGuid();
}
