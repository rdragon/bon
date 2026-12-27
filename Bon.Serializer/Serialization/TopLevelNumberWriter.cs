namespace Bon.Serializer.Serialization;

internal static class TopLevelNumberWriter
{
    private static readonly Delegate[] _writers =
    [
        WriteByte,
        WriteSByte,
        WriteShrunkShort,
        WriteShrunkUShort,
        WriteShrunkInt,
        WriteShrunkUInt,
        WriteShrunkLong,
        WriteShrunkULong,
    ];

    public static Action<BonOutput, T> GetWriter<T>(TopLevelNumberType topLevelNumberType) =>
        (Action<BonOutput, T>)_writers[(int)topLevelNumberType - 1];

    private static void WriteByte(BonOutput output, byte value)
    {
        WriteSchemaType(output, SchemaType.Byte);
        NativeSerializer.WriteByte(output.Writer, value);
    }

    private static void WriteSByte(BonOutput output, sbyte value)
    {
        WriteSchemaType(output, SchemaType.SByte);
        NativeSerializer.WriteSByte(output.Writer, value);
    }

    private static void WriteShort(BonOutput output, short value)
    {
        WriteSchemaType(output, SchemaType.Short);
        NativeSerializer.WriteShort(output.Writer, value);
    }

    private static void WriteUShort(BonOutput output, ushort value)
    {
        WriteSchemaType(output, SchemaType.UShort);
        NativeSerializer.WriteUShort(output.Writer, value);
    }

    private static void WriteInt(BonOutput output, int value)
    {
        WriteSchemaType(output, SchemaType.Int);
        NativeSerializer.WriteInt(output.Writer, value);
    }

    private static void WriteUInt(BonOutput output, uint value)
    {
        WriteSchemaType(output, SchemaType.UInt);
        NativeSerializer.WriteUInt(output.Writer, value);
    }

    private static void WriteLong(BonOutput output, long value)
    {
        WriteSchemaType(output, SchemaType.Long);
        NativeSerializer.WriteLong(output.Writer, value);
    }

    private static void WriteULong(BonOutput output, ulong value)
    {
        WriteSchemaType(output, SchemaType.ULong);
        NativeSerializer.WriteULong(output.Writer, value);
    }

    private static void WriteShrunkShort(BonOutput output, short value) => WriteShrunkLong(output, value);

    private static void WriteShrunkUShort(BonOutput output, ushort value) => WriteShrunkULong(output, value);

    private static void WriteShrunkInt(BonOutput output, int value) => WriteShrunkLong(output, value);

    private static void WriteShrunkUInt(BonOutput output, uint value) => WriteShrunkULong(output, value);

    private static void WriteShrunkLong(BonOutput output, long value)
    {
        if (value >= 0)
        {
            if (value <= byte.MaxValue)
            {
                WriteByte(output, (byte)value);
            }
            else if (value <= short.MaxValue)
            {
                WriteShort(output, (short)value);
            }
            else if (value <= int.MaxValue)
            {
                WriteInt(output, (int)value);
            }
            else
            {
                WriteLong(output, value);
            }
        }
        else if (value >= sbyte.MinValue)
        {
            WriteSByte(output, (sbyte)value);
        }
        else if (value >= short.MinValue)
        {
            WriteShort(output, (short)value);
        }
        else if (value >= int.MinValue)
        {
            WriteInt(output, (int)value);
        }
        else
        {
            WriteLong(output, value);
        }
    }

    private static void WriteShrunkULong(BonOutput output, ulong value)
    {
        if (value <= byte.MaxValue)
        {
            WriteByte(output, (byte)value);
        }
        else if (value <= ushort.MaxValue)
        {
            WriteUShort(output, (ushort)value);
        }
        else if (value <= uint.MaxValue)
        {
            WriteUInt(output, (uint)value);
        }
        else
        {
            WriteULong(output, value);
        }
    }

    private static void WriteSchemaType(BonOutput output, SchemaType schemaType)
    {
        if (output.Options?.IncludeHeader != false)
        {
            output.Writer.Write((byte)schemaType);
        }
    }
}
