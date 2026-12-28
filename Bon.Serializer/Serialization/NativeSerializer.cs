namespace Bon.Serializer.Serialization;

// This class is directly used by the source generated code.
public static class NativeSerializer
{
    // It's good to have methods for both the nullable and non-nullable case (except for reference types).
    // The main reason is that you can't cast an Action<int?> to an Action<int>, for example.

    // Bookmark 659516266 (native serialization)
    // For every type that can be found at bookmark 293228595 there should be two methods defined here (one reader and one writer).
    // The naming of these methods is important, it should follow the type name.
    public static void WriteString(BinaryWriter writer, string? value) => NativeWriter.WriteString(writer, value);
    public static void WriteBool(BinaryWriter writer, bool value) => writer.Write(value);
    public static void WriteByte(BinaryWriter writer, byte value) => writer.Write(value);
    public static void WriteSByte(BinaryWriter writer, sbyte value) => writer.Write(value);
    public static void WriteShort(BinaryWriter writer, short value) => writer.Write(value);
    public static void WriteUShort(BinaryWriter writer, ushort value) => writer.Write(value);
    public static void WriteInt(BinaryWriter writer, int value) => writer.Write(value);
    public static void WriteUInt(BinaryWriter writer, uint value) => writer.Write(value);
    public static void WriteLong(BinaryWriter writer, long value) => writer.Write(value);
    public static void WriteULong(BinaryWriter writer, ulong value) => writer.Write(value);
    public static void WriteFloat(BinaryWriter writer, float value) => writer.Write(value);
    public static void WriteDouble(BinaryWriter writer, double value) => writer.Write(value);
    public static void WriteDecimal(BinaryWriter writer, decimal value) => NativeWriter.WriteDecimal(writer, value);
    public static void WriteGuid(BinaryWriter writer, Guid value) => NativeWriter.WriteGuid(writer, value);
    public static void WriteChar(BinaryWriter writer, char value) => WholeNumberSerializer.Write(writer, value.ToNullableULong());
    public static void WriteDateTime(BinaryWriter writer, DateTime value) => writer.Write(value.ToLong());
    public static void WriteDateTimeOffset(BinaryWriter writer, DateTimeOffset value) => writer.Write(value.ToLong());
    public static void WriteTimeSpan(BinaryWriter writer, TimeSpan value) => writer.Write(value.ToLong());
    public static void WriteDateOnly(BinaryWriter writer, DateOnly value) => WholeNumberSerializer.Write(writer, value.ToNullableULong());
    public static void WriteTimeOnly(BinaryWriter writer, TimeOnly value) => writer.Write(value.ToLong());

    public static void WriteNullableBool(BinaryWriter writer, bool? value) => NativeWriter.WriteBool(writer, value);
    public static void WriteNullableByte(BinaryWriter writer, byte? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableSByte(BinaryWriter writer, sbyte? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableShort(BinaryWriter writer, short? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableUShort(BinaryWriter writer, ushort? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableInt(BinaryWriter writer, int? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableUInt(BinaryWriter writer, uint? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableLong(BinaryWriter writer, long? value) => WholeNumberSerializer.WriteSigned(writer, value);
    public static void WriteNullableULong(BinaryWriter writer, ulong? value) => WholeNumberSerializer.Write(writer, value);
    public static void WriteNullableFloat(BinaryWriter writer, float? value) => FractionalNumberSerializer.Write(writer, value);
    public static void WriteNullableDouble(BinaryWriter writer, double? value) => FractionalNumberSerializer.Write(writer, value);
    public static void WriteNullableDecimal(BinaryWriter writer, decimal? value) => NativeWriter.WriteDecimal(writer, value);
    public static void WriteNullableGuid(BinaryWriter writer, Guid? value) => NativeWriter.WriteGuid(writer, value);
    public static void WriteNullableChar(BinaryWriter writer, char? value) => WholeNumberSerializer.Write(writer, value?.ToNullableULong());
    public static void WriteNullableDateTime(BinaryWriter writer, DateTime? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());
    public static void WriteNullableDateTimeOffset(BinaryWriter writer, DateTimeOffset? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());
    public static void WriteNullableTimeSpan(BinaryWriter writer, TimeSpan? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());
    public static void WriteNullableDateOnly(BinaryWriter writer, DateOnly? value) => WholeNumberSerializer.Write(writer, value?.ToNullableULong());
    public static void WriteNullableTimeOnly(BinaryWriter writer, TimeOnly? value) => WholeNumberSerializer.WriteSigned(writer, value?.ToLong());

    public static string? ReadString(BonReader reader) => NativeReader.ReadString(reader);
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
    public static decimal ReadDecimal(BonReader reader) => NativeReader.ReadDecimal(reader) ?? default;
    public static Guid ReadGuid(BonReader reader) => NativeReader.ReadGuid(reader) ?? default;
    public static char ReadChar(BonReader reader) => ReadNullableChar(reader) ?? default;
    public static DateTime ReadDateTime(BonReader reader) => reader.ReadInt64().ToDateTime();
    public static DateTimeOffset ReadDateTimeOffset(BonReader reader) => reader.ReadInt64().ToDateTimeOffset();
    public static TimeSpan ReadTimeSpan(BonReader reader) => reader.ReadInt64().ToTimeSpan();
    public static DateOnly ReadDateOnly(BonReader reader) => ReadNullableDateOnly(reader) ?? default;
    public static TimeOnly ReadTimeOnly(BonReader reader) => reader.ReadInt64().ToTimeOnly();

    public static bool? ReadNullableBool(BonReader reader) => NativeReader.ReadBool(reader);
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
    public static decimal? ReadNullableDecimal(BonReader reader) => NativeReader.ReadDecimal(reader);
    public static Guid? ReadNullableGuid(BonReader reader) => NativeReader.ReadGuid(reader);
    public static char? ReadNullableChar(BonReader reader) => (char?)ReadNullableUShort(reader);
    public static DateTime? ReadNullableDateTime(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.TryToDateTime();
    public static DateTimeOffset? ReadNullableDateTimeOffset(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.TryToDateTimeOffset();
    public static TimeSpan? ReadNullableTimeSpan(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.ToTimeSpan();
    public static DateOnly? ReadNullableDateOnly(BonReader reader) => ((long?)WholeNumberSerializer.Read(reader))?.TryToDateOnly();
    public static TimeOnly? ReadNullableTimeOnly(BonReader reader) => WholeNumberSerializer.ReadSigned(reader)?.TryToTimeOnly();

    // All nullable integers share one of two schemas. The number can be too large if the member had a larger type when the message
    // was written. It is then converted in the same way as at INativeSource: the result is the closest number that fits.

    private static T? Clamp<T>(ulong? value) where T : struct, INumber<T> => value is { } number ? T.CreateSaturating(number) : null;
    private static T? Clamp<T>(long? value) where T : struct, INumber<T> => value is { } number ? T.CreateSaturating(number) : null;
}
