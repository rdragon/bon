using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization;

public static class NativeReader
{
    /// <summary>
    /// Called before reading a value of a recursive type, which can be nested arbitrarily deep.
    /// Throws an exception if the stack is almost full, because a stack overflow cannot be caught and terminates the process.
    /// </summary>
    public static void EnsureSufficientStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new DeserializationFailedException("The data is nested too deeply.");
        }
    }

    public static string? ReadString(BinaryReader reader) => reader.ReadByte() == NativeWriter.NULL ? null : reader.ReadString();

    /// <summary>
    /// Every number other than zero is true.
    /// Numbers other than 0 and 1 occur when the member was a number at the time the message was written. A bool? has the same
    /// schema as the nullable unsigned integers, so the value can take up more than one byte.
    /// </summary>
    public static bool? ReadBool(BinaryReader reader) => WholeNumberSerializer.Read(reader) is { } number ? number != 0 : null;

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
