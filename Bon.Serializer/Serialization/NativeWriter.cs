using System.Runtime.CompilerServices;

namespace Bon.Serializer.Serialization;

public static class NativeWriter
{
    public const byte NULL = 255;
    public const byte NOT_NULL = 254;

    /// <summary>
    /// Called before writing a value of a recursive type, which can be nested arbitrarily deep or even refer to itself.
    /// Throws an exception if the stack is almost full, because a stack overflow cannot be caught and terminates the process.
    /// </summary>
    public static void EnsureSufficientStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new InvalidOperationException("The value is nested too deeply. Perhaps it refers to itself?");
        }
    }

    public static void WriteString(BinaryWriter writer, string? value)
    {
        if (value is null)
        {
            writer.Write(NULL);
        }
        else
        {
            writer.Write(NOT_NULL);
            writer.Write(value);
        }
    }

    public static void WriteBool(BinaryWriter writer, bool? value)
    {
        writer.Write(value switch
        {
            false => (byte)0,
            true => (byte)1,
            null => NULL,
        });
    }

    public static void WriteDecimal(BinaryWriter writer, decimal? value)
    {
        if (value is decimal d)
        {
            writer.Write(NOT_NULL);
            writer.Write(d);
        }
        else
        {
            writer.Write(NULL);
        }
    }

    public static void WriteGuid(BinaryWriter writer, Guid? value) =>
        WriterStore.WriteByteArray(writer, value?.ToByteArray());
}
