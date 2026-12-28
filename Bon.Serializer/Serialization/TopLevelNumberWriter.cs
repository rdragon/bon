namespace Bon.Serializer.Serialization;

/// <summary>
/// Writes a message that consists of a single number, using the smallest schema type that the number fits in.
/// </summary>
internal static class TopLevelNumberWriter
{
    /// <summary>
    /// Returns false if <typeparamref name="T"/> is not an integer type.
    /// The JIT compiler only keeps the branch of <typeparamref name="T"/>.
    /// </summary>
    public static bool TryWrite<T>(BonWriter writer, T value, bool includeHeader)
    {
        if (typeof(T) == typeof(byte)) WriteUnsigned(writer, (byte)(object)value!, includeHeader);
        else if (typeof(T) == typeof(ushort)) WriteUnsigned(writer, (ushort)(object)value!, includeHeader);
        else if (typeof(T) == typeof(uint)) WriteUnsigned(writer, (uint)(object)value!, includeHeader);
        else if (typeof(T) == typeof(ulong)) WriteUnsigned(writer, (ulong)(object)value!, includeHeader);
        else if (typeof(T) == typeof(sbyte)) WriteSByte(writer, (sbyte)(object)value!, includeHeader);
        else if (typeof(T) == typeof(short)) WriteSigned(writer, (short)(object)value!, includeHeader);
        else if (typeof(T) == typeof(int)) WriteSigned(writer, (int)(object)value!, includeHeader);
        else if (typeof(T) == typeof(long)) WriteSigned(writer, (long)(object)value!, includeHeader);
        else return false;

        return true;
    }

    private static void WriteSByte(BonWriter writer, sbyte value, bool includeHeader)
    {
        WriteHeader(writer, SchemaType.SByte, includeHeader);
        writer.Write(value);
    }

    private static void WriteSigned(BonWriter writer, long value, bool includeHeader)
    {
        switch (value)
        {
            case >= 0 and <= byte.MaxValue: WriteHeader(SchemaType.Byte); writer.Write((byte)value); break;
            case >= sbyte.MinValue and < 0: WriteHeader(SchemaType.SByte); writer.Write((sbyte)value); break;
            case >= short.MinValue and <= short.MaxValue: WriteHeader(SchemaType.Short); writer.Write((short)value); break;
            case >= int.MinValue and <= int.MaxValue: WriteHeader(SchemaType.Int); writer.Write((int)value); break;
            default: WriteHeader(SchemaType.Long); writer.Write(value); break;
        }

        void WriteHeader(SchemaType schemaType) => TopLevelNumberWriter.WriteHeader(writer, schemaType, includeHeader);
    }

    private static void WriteUnsigned(BonWriter writer, ulong value, bool includeHeader)
    {
        switch (value)
        {
            case <= byte.MaxValue: WriteHeader(SchemaType.Byte); writer.Write((byte)value); break;
            case <= ushort.MaxValue: WriteHeader(SchemaType.UShort); writer.Write((ushort)value); break;
            case <= uint.MaxValue: WriteHeader(SchemaType.UInt); writer.Write((uint)value); break;
            default: WriteHeader(SchemaType.ULong); writer.Write(value); break;
        }

        void WriteHeader(SchemaType schemaType) => TopLevelNumberWriter.WriteHeader(writer, schemaType, includeHeader);
    }

    private static void WriteHeader(BonWriter writer, SchemaType schemaType, bool includeHeader)
    {
        if (includeHeader)
        {
            writer.Write((byte)schemaType);
        }
    }
}
