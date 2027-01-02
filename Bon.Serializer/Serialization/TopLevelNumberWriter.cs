namespace Bon.Serializer.Serialization;

/// <summary>
/// Writes a message that consists of a single number, using the smallest schema type that the number fits in.
/// If a signed and an unsigned schema type of the same size both fit, a signed type uses the signed one.
/// </summary>
internal static class TopLevelNumberWriter
{
    /// <summary>
    /// Returns false if <typeparamref name="T"/> is not an integer type.
    /// The JIT compiler only keeps the branch of <typeparamref name="T"/>.
    /// </summary>
    public static bool TryWrite<T>(BonWriter writer, T value)
    {
        if (typeof(T) == typeof(byte)) WriteUnsigned(writer, (byte)(object)value!);
        else if (typeof(T) == typeof(ushort)) WriteUnsigned(writer, (ushort)(object)value!);
        else if (typeof(T) == typeof(uint)) WriteUnsigned(writer, (uint)(object)value!);
        else if (typeof(T) == typeof(ulong)) WriteUnsigned(writer, (ulong)(object)value!);
        else if (typeof(T) == typeof(sbyte)) WriteSigned(writer, (sbyte)(object)value!);
        else if (typeof(T) == typeof(short)) WriteSigned(writer, (short)(object)value!);
        else if (typeof(T) == typeof(int)) WriteSigned(writer, (int)(object)value!);
        else if (typeof(T) == typeof(long)) WriteSigned(writer, (long)(object)value!);
        else return false;

        return true;
    }

    private static void WriteSigned(BonWriter writer, long value)
    {
        switch (value)
        {
            case >= sbyte.MinValue and <= sbyte.MaxValue: WriteHeader(SchemaType.SByte); writer.Write((sbyte)value); break;
            case >= 0 and <= byte.MaxValue: WriteHeader(SchemaType.Byte); writer.Write((byte)value); break;
            case >= short.MinValue and <= short.MaxValue: WriteHeader(SchemaType.Short); writer.Write((short)value); break;
            case >= 0 and <= ushort.MaxValue: WriteHeader(SchemaType.UShort); writer.Write((ushort)value); break;
            case >= int.MinValue and <= int.MaxValue: WriteHeader(SchemaType.Int); writer.Write((int)value); break;
            case >= 0 and <= uint.MaxValue: WriteHeader(SchemaType.UInt); writer.Write((uint)value); break;
            default: WriteHeader(SchemaType.Long); writer.Write(value); break;
        }

        void WriteHeader(SchemaType schemaType) => writer.Write((byte)schemaType);
    }

    private static void WriteUnsigned(BonWriter writer, ulong value)
    {
        switch (value)
        {
            case <= byte.MaxValue: WriteHeader(SchemaType.Byte); writer.Write((byte)value); break;
            case <= ushort.MaxValue: WriteHeader(SchemaType.UShort); writer.Write((ushort)value); break;
            case <= uint.MaxValue: WriteHeader(SchemaType.UInt); writer.Write((uint)value); break;
            default: WriteHeader(SchemaType.ULong); writer.Write(value); break;
        }

        void WriteHeader(SchemaType schemaType) => writer.Write((byte)schemaType);
    }
}
