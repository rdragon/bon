using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Bon.Serializer.Serialization;

// This class is directly used by the source generated code.
public static class NativeSerializer
{
    public const byte NULL = 255;
    public const byte NOT_NULL = 254;

    // It's good to have methods for both the nullable and non-nullable case (except for reference types).
    // The main reason is that you can't cast an Action<int?> to an Action<int>, for example.

    // Bookmark 659516266 (native serialization)
    // For every type that can be found at bookmark 293228595 there should be two methods defined here (one reader and one writer).
    // A type with a fixed width, see NativeDefinition.FixedWidth, also needs both methods for a span of bytes.
    // The naming of these methods is important, it should follow the type name.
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

    public static void WriteBool(BonWriter writer, bool value) => writer.Write(value);
    public static void WriteByte(BonWriter writer, byte value) => writer.Write(value);
    public static void WriteSByte(BonWriter writer, sbyte value) => writer.Write(value);
    public static void WriteShort(BonWriter writer, short value) => writer.Write(value);
    public static void WriteUShort(BonWriter writer, ushort value) => writer.Write(value);
    public static void WriteInt(BonWriter writer, int value) => writer.Write(value);
    public static void WriteUInt(BonWriter writer, uint value) => writer.Write(value);
    public static void WriteLong(BonWriter writer, long value) => writer.Write(value);
    public static void WriteULong(BonWriter writer, ulong value) => writer.Write(value);
    public static void WriteFloat(BonWriter writer, float value) => writer.Write(value);
    public static void WriteDouble(BonWriter writer, double value) => writer.Write(value);
    public static void WriteDecimal(BonWriter writer, decimal value) => WriteNullableDecimal(writer, value);

    /// <summary>
    /// Writes the same as for a byte array with the bytes of the Guid.
    /// </summary>
    public static void WriteGuid(BonWriter writer, Guid value)
    {
        var bytes = writer.Take(17);
        bytes[0] = 16; // The number of bytes, see WholeNumberSerializer.
        value.TryWriteBytes(bytes[1..]);
    }

    public static void WriteChar(BonWriter writer, char value) => WholeNumberSerializer.Write(writer, value.ToNullableULong());
    public static void WriteDateTime(BonWriter writer, DateTime value) => writer.Write(value.ToLong());
    public static void WriteDateTimeOffset(BonWriter writer, DateTimeOffset value) => writer.Write(value.ToLong());
    public static void WriteTimeSpan(BonWriter writer, TimeSpan value) => writer.Write(value.ToLong());
    public static void WriteDateOnly(BonWriter writer, DateOnly value) => WholeNumberSerializer.Write(writer, value.ToNullableULong());
    public static void WriteTimeOnly(BonWriter writer, TimeOnly value) => writer.Write(value.ToLong());

    public static void WriteNullableBool(BonWriter writer, bool? value) => writer.Write(value switch { false => (byte)0, true => (byte)1, null => NULL });
    public static void WriteNullableByte(BonWriter writer, byte? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableSByte(BonWriter writer, sbyte? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableShort(BonWriter writer, short? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableUShort(BonWriter writer, ushort? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableInt(BonWriter writer, int? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableUInt(BonWriter writer, uint? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableLong(BonWriter writer, long? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableULong(BonWriter writer, ulong? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableFloat(BonWriter writer, float? value) => FractionalNumberSerializer.Write(writer, value);
    public static void WriteNullableDouble(BonWriter writer, double? value) => FractionalNumberSerializer.Write(writer, value);
    public static void WriteNullableChar(BonWriter writer, char? value) => WholeNumberSerializer.Write(writer, value?.ToNullableULong());
    public static void WriteNullableDateTime(BonWriter writer, DateTime? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());
    public static void WriteNullableDateTimeOffset(BonWriter writer, DateTimeOffset? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());
    public static void WriteNullableTimeSpan(BonWriter writer, TimeSpan? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());
    public static void WriteNullableDateOnly(BonWriter writer, DateOnly? value) => WholeNumberSerializer.Write(writer, value?.ToNullableULong());
    public static void WriteNullableTimeOnly(BonWriter writer, TimeOnly? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());

    public static void WriteNullableDecimal(BonWriter writer, decimal? value)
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
    public static void WriteNullableGuid(BonWriter writer, Guid? value)
    {
        if (value is Guid guid)
        {
            WriteGuid(writer, guid);
        }
        else
        {
            writer.Write(NULL);
        }
    }

    public static string? ReadString(BonReader reader) => reader.ReadByte() == NULL ? null : reader.ReadString();
    public static bool ReadBool(BonReader reader) => reader.ReadByte() != 0;
    public static byte ReadByte(BonReader reader) => reader.ReadByte();
    public static sbyte ReadSByte(BonReader reader) => reader.ReadSByte();
    public static short ReadShort(BonReader reader) => reader.ReadInt16();
    public static ushort ReadUShort(BonReader reader) => reader.ReadUInt16();
    public static int ReadInt(BonReader reader) => reader.ReadInt32();
    public static uint ReadUInt(BonReader reader) => reader.ReadUInt32();
    public static long ReadLong(BonReader reader) => reader.ReadInt64();
    public static ulong ReadULong(BonReader reader) => reader.ReadUInt64();
    public static float ReadFloat(BonReader reader) => reader.ReadSingle();
    public static double ReadDouble(BonReader reader) => reader.ReadDouble();
    public static decimal ReadDecimal(BonReader reader) => reader.ReadByte() == NULL ? default : reader.ReadDecimal();
    public static Guid ReadGuid(BonReader reader) => ReadNullableGuid(reader) ?? default;
    public static char ReadChar(BonReader reader) => ReadNullableChar(reader) ?? default;
    public static DateTime ReadDateTime(BonReader reader) => reader.ReadInt64().ToDateTime();
    public static DateTimeOffset ReadDateTimeOffset(BonReader reader) => reader.ReadInt64().ToDateTimeOffset();
    public static TimeSpan ReadTimeSpan(BonReader reader) => reader.ReadInt64().ToTimeSpan();
    public static DateOnly ReadDateOnly(BonReader reader) => ReadNullableDateOnly(reader) ?? default;
    public static TimeOnly ReadTimeOnly(BonReader reader) => reader.ReadInt64().ToTimeOnly();

    /// <summary>
    /// Every number other than zero is true.
    /// Numbers other than 0 and 1 occur when the member was a number at the time the message was written. A bool? has the same
    /// schema as the nullable unsigned integers, so the value can take up more than one byte.
    /// </summary>
    public static bool? ReadNullableBool(BonReader reader) => WholeNumberSerializer.Read(reader) is { } number ? number != 0 : null;

    public static byte? ReadNullableByte(BonReader reader) => Clamp<byte>(WholeNumberSerializer.Read(reader));
    public static sbyte? ReadNullableSByte(BonReader reader) => Clamp<sbyte>(WholeNumberSerializer.ReadSigned(reader));
    public static short? ReadNullableShort(BonReader reader) => Clamp<short>(WholeNumberSerializer.ReadSigned(reader));
    public static ushort? ReadNullableUShort(BonReader reader) => Clamp<ushort>(WholeNumberSerializer.Read(reader));
    public static int? ReadNullableInt(BonReader reader) => Clamp<int>(WholeNumberSerializer.ReadSigned(reader));
    public static uint? ReadNullableUInt(BonReader reader) => Clamp<uint>(WholeNumberSerializer.Read(reader));
    public static long? ReadNullableLong(BonReader reader) => WholeNumberSerializer.ReadSigned(reader);
    public static ulong? ReadNullableULong(BonReader reader) => WholeNumberSerializer.Read(reader);
    public static float? ReadNullableFloat(BonReader reader) => (float?)FractionalNumberSerializer.Read(reader);
    public static double? ReadNullableDouble(BonReader reader) => FractionalNumberSerializer.Read(reader);
    public static decimal? ReadNullableDecimal(BonReader reader) => reader.ReadByte() == NULL ? null : reader.ReadDecimal();
    public static char? ReadNullableChar(BonReader reader) => (char?)ReadNullableUShort(reader);
    public static DateTime? ReadNullableDateTime(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.TryToDateTime();
    public static DateTimeOffset? ReadNullableDateTimeOffset(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.TryToDateTimeOffset();
    public static TimeSpan? ReadNullableTimeSpan(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.ToTimeSpan();
    public static DateOnly? ReadNullableDateOnly(BonReader reader) => ((long?)WholeNumberSerializer.Read(reader))?.TryToDateOnly();
    public static TimeOnly? ReadNullableTimeOnly(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.TryToTimeOnly();

    /// <summary>
    /// The value can be a byte array of any length. Returns null if it does not have the length of a Guid.
    /// </summary>
    public static Guid? ReadNullableGuid(BonReader reader)
    {
        if (IntSerializer.Read(reader) is not int count)
        {
            return null;
        }

        // The count does not have to be checked, because nothing is allocated and Take checks whether there are enough bytes.
        if (count == 16)
        {
            return new Guid(reader.Take(16));
        }

        IntSerializer.CheckCount(reader, count);
        reader.Skip(count);

        return null;
    }

    /// <summary>
    /// Does the same as <see cref="ReadString"/>, but without creating a string.
    /// </summary>
    internal static void SkipString(BonReader reader)
    {
        if (reader.ReadByte() != NULL)
        {
            reader.SkipString();
        }
    }

    // The values that always take up the same number of bytes. The generated code takes the bytes of multiple values at once, see
    // BonReader.Take and BonWriter.Take.

    public static bool ReadBool(ReadOnlySpan<byte> bytes) => bytes[0] != 0;
    public static byte ReadByte(ReadOnlySpan<byte> bytes) => bytes[0];
    public static sbyte ReadSByte(ReadOnlySpan<byte> bytes) => (sbyte)bytes[0];
    public static short ReadShort(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadInt16LittleEndian(bytes);
    public static ushort ReadUShort(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);
    public static int ReadInt(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadInt32LittleEndian(bytes);
    public static uint ReadUInt(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    public static long ReadLong(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadInt64LittleEndian(bytes);
    public static ulong ReadULong(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    public static float ReadFloat(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadSingleLittleEndian(bytes);
    public static double ReadDouble(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadDoubleLittleEndian(bytes);
    public static DateTime ReadDateTime(ReadOnlySpan<byte> bytes) => ReadLong(bytes).ToDateTime();
    public static DateTimeOffset ReadDateTimeOffset(ReadOnlySpan<byte> bytes) => ReadLong(bytes).ToDateTimeOffset();
    public static TimeSpan ReadTimeSpan(ReadOnlySpan<byte> bytes) => ReadLong(bytes).ToTimeSpan();
    public static TimeOnly ReadTimeOnly(ReadOnlySpan<byte> bytes) => ReadLong(bytes).ToTimeOnly();


    public static void WriteBool(Span<byte> bytes, bool value) => bytes[0] = value ? (byte)1 : (byte)0;
    public static void WriteByte(Span<byte> bytes, byte value) => bytes[0] = value;
    public static void WriteSByte(Span<byte> bytes, sbyte value) => bytes[0] = (byte)value;
    public static void WriteShort(Span<byte> bytes, short value) => BinaryPrimitives.WriteInt16LittleEndian(bytes, value);
    public static void WriteUShort(Span<byte> bytes, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
    public static void WriteInt(Span<byte> bytes, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
    public static void WriteUInt(Span<byte> bytes, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
    public static void WriteLong(Span<byte> bytes, long value) => BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
    public static void WriteULong(Span<byte> bytes, ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
    public static void WriteFloat(Span<byte> bytes, float value) => BinaryPrimitives.WriteSingleLittleEndian(bytes, value);
    public static void WriteDouble(Span<byte> bytes, double value) => BinaryPrimitives.WriteDoubleLittleEndian(bytes, value);
    public static void WriteDateTime(Span<byte> bytes, DateTime value) => WriteLong(bytes, value.ToLong());
    public static void WriteDateTimeOffset(Span<byte> bytes, DateTimeOffset value) => WriteLong(bytes, value.ToLong());
    public static void WriteTimeSpan(Span<byte> bytes, TimeSpan value) => WriteLong(bytes, value.ToLong());
    public static void WriteTimeOnly(Span<byte> bytes, TimeOnly value) => WriteLong(bytes, value.ToLong());

    // All nullable integers share one of two schemas. The number can be too large if the member had a larger type when the message
    // was written. It is then converted in the same way as at INativeSource: the result is the closest number that fits.

    private static T? Clamp<T>(ulong? value) where T : struct, INumber<T> => value is { } number ? T.CreateSaturating(number) : null;
    private static T? Clamp<T>(long? value) where T : struct, INumber<T> => value is { } number ? T.CreateSaturating(number) : null;

    /// <summary>
    /// Writes a collection of numbers or enum values all at once, see <see cref="BonWriter.WriteNumbers"/>.
    /// </summary>
    public static void WriteNumbers<T>(BonWriter writer, IEnumerable<T>? collection) where T : unmanaged
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        if (collection is null)
        {
            IntSerializer.WriteNull(writer);
            return;
        }

        var numbers = GetSpan(collection);
        IntSerializer.Write(writer, numbers.Length);
        writer.WriteNumbers(numbers);
    }

    /// <summary>
    /// Writes a collection of nullable numbers of type byte, sbyte, short, ushort, int, uint, long, ulong, float or double.
    /// </summary>
    public static void WriteNullableNumbers<T>(BonWriter writer, IEnumerable<T?>? collection)
        where T : struct, INumber<T>, IMinMaxValue<T>
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        if (collection is null)
        {
            IntSerializer.WriteNull(writer);
            return;
        }

        var numbers = GetSpan(collection);
        IntSerializer.Write(writer, numbers.Length);

        if (typeof(T) == typeof(float) || typeof(T) == typeof(double))
        {
            FractionalNumberSerializer.WriteNullableNumbers(writer, numbers);
        }
        else
        {
            WholeNumberSerializer.WriteNullableNumbers(writer, numbers);
        }
    }

    /// <summary>
    /// Fills the span with the elements that were written by <see cref="WriteNullableNumbers"/>, for any of the integer types.
    /// The number of elements must already have been read.
    /// </summary>
    public static void ReadNullableIntegers<T>(BonReader reader, Span<T?> elements) where T : struct, IBinaryInteger<T>, IMinMaxValue<T>
    {
        // The argument is a constant for the JIT compiler.
        WholeNumberSerializer.ReadNullableNumbers(reader, elements, isSigned: T.MinValue != T.Zero);
    }

    /// <summary>
    /// Returns the elements of the collection. Anything other than an array or list is copied.
    /// </summary>
    internal static ReadOnlySpan<T> GetSpan<T>(IEnumerable<T> collection)
    {
        if (collection is List<T> list)
        {
            // If another thread changes the list while it is being written, then this is not always noticed. The message can then
            // contain a mix of old, new and default elements. Accepted, because a List does not support this in general.
            return CollectionsMarshal.AsSpan(list);
        }

        // This cannot be combined with the code above, because then the array would first be converted to a Span,
        // which throws if it is an array of a derived type.
        return collection as T[] ?? [.. collection];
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
}
