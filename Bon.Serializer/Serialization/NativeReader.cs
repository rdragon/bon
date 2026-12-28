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

    public static string? ReadString(BonReader reader) => reader.ReadByte() == NativeWriter.NULL ? null : reader.ReadString();

    /// <summary>
    /// Every number other than zero is true.
    /// Numbers other than 0 and 1 occur when the member was a number at the time the message was written. A bool? has the same
    /// schema as the nullable unsigned integers, so the value can take up more than one byte.
    /// </summary>
    public static bool? ReadBool(BonReader reader) => WholeNumberSerializer.Read(reader) is { } number ? number != 0 : null;

    public static decimal? ReadDecimal(BonReader reader) => reader.ReadByte() == NativeWriter.NULL ? null : reader.ReadDecimal();

    public static byte[] ReadBytes(BonReader reader, int count) => reader.ReadBytes(count);

    public static Guid? ReadGuid(BonReader reader) => CollectionDeserializer.ReadByteArray(reader)?.ToGuid();
}
