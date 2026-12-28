using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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

    /// <summary>
    /// Called when a value has a type that derives from the class that it should be written as.
    /// This is a separate method to keep the generated methods small.
    /// </summary>
    [DoesNotReturn]
    public static void ThrowDerivedType(object value, Type type)
    {
        throw new InvalidOperationException(
            $"Cannot serialize '{value.GetType()}' as '{type}' because the members of the derived class would be lost. " +
            $"Use an interface or abstract class with [BonDerivedType] attributes instead of '{type}'.");
    }

    public static void WriteString(BonWriter writer, string? value)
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

    public static void WriteBool(BonWriter writer, bool? value)
    {
        writer.Write(value switch
        {
            false => (byte)0,
            true => (byte)1,
            null => NULL,
        });
    }

    public static void WriteDecimal(BonWriter writer, decimal? value)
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

    /// <summary>
    /// Writes the same as for a byte array with the bytes of the Guid.
    /// </summary>
    public static void WriteGuid(BonWriter writer, Guid? value)
    {
        if (value is Guid guid)
        {
            Span<byte> bytes = stackalloc byte[16];
            guid.TryWriteBytes(bytes);
            IntSerializer.Write(writer, bytes.Length);
            writer.Write(bytes);
        }
        else
        {
            writer.Write(NULL);
        }
    }

    /// <summary>
    /// Writes a collection of numbers all at once, see <see cref="BonWriter.WriteNumbers"/>.
    /// </summary>
    public static void WriteNumbers<T>(BonWriter writer, IEnumerable<T>? collection) where T : unmanaged, INumber<T>
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        if (collection is null)
        {
            IntSerializer.WriteNull(writer);
            return;
        }

        var numbers = collection is List<T> list ? CollectionsMarshal.AsSpan(list) : collection as T[] ?? collection.ToArray();
        IntSerializer.Write(writer, numbers.Length);
        writer.WriteNumbers<T>(numbers);
    }
}
