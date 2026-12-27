using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Bon.Serializer.Deserialization;

internal static class JsonToBonSerializer
{
    public static void Serialize(BinaryWriter writer, JsonNode? jsonNode, Schema schema)
    {
        switch (schema)
        {
            case { IsNative: true }: SerializeNative(writer, jsonNode, schema); break;
            case { IsUnion: true }: SerializeUnion(writer, jsonNode, schema); break;
            case { IsArray: true }: SerializeArray(writer, jsonNode, schema); break;
            default: SerializeRecordLike(writer, jsonNode, schema.IsNullable, schema); break;
        }
    }

    private static void SerializeNative(BinaryWriter writer, JsonNode? jsonNode, Schema schema)
    {
        switch (schema.SchemaType)
        {
            case SchemaType.String: NativeSerializer.WriteString(writer, jsonNode?.GetValue<string>()); break;
            case SchemaType.Byte: NativeSerializer.WriteByte(writer, ExpectNotNull(jsonNode).GetValue<byte>()); break;
            case SchemaType.SByte: NativeSerializer.WriteSByte(writer, ExpectNotNull(jsonNode).GetValue<sbyte>()); break;
            case SchemaType.Short: NativeSerializer.WriteShort(writer, ExpectNotNull(jsonNode).GetValue<short>()); break;
            case SchemaType.UShort: NativeSerializer.WriteUShort(writer, ExpectNotNull(jsonNode).GetValue<ushort>()); break;
            case SchemaType.Int: NativeSerializer.WriteInt(writer, ExpectNotNull(jsonNode).GetValue<int>()); break;
            case SchemaType.UInt: NativeSerializer.WriteUInt(writer, ExpectNotNull(jsonNode).GetValue<uint>()); break;
            case SchemaType.Long: NativeSerializer.WriteLong(writer, ExpectNotNull(jsonNode).GetValue<long>()); break;
            case SchemaType.ULong: NativeSerializer.WriteULong(writer, ExpectNotNull(jsonNode).GetValue<ulong>()); break;
            case SchemaType.Float: NativeSerializer.WriteFloat(writer, (float)GetDouble(ExpectNotNull(jsonNode))); break;
            case SchemaType.Double: NativeSerializer.WriteDouble(writer, GetDouble(ExpectNotNull(jsonNode))); break;
            // The JSON does not tell whether the number was a float or a double, so a float? is written back as a double?.
            case SchemaType.FractionalNumber: NativeSerializer.WriteNullableDouble(writer, jsonNode is null ? null : GetDouble(jsonNode)); break;
            case SchemaType.NullableDecimal: NativeSerializer.WriteNullableDecimal(writer, jsonNode?.GetValue<decimal>()); break;
            case SchemaType.WholeNumber: WholeNumberSerializer.Write(writer, jsonNode?.GetValue<ulong>()); break;
            case SchemaType.SignedWholeNumber: WholeNumberSerializer.WriteSigned(writer, jsonNode?.GetValue<long>()); break;
            case SchemaType.Char: NativeSerializer.WriteNullableChar(writer, (char?)jsonNode?.GetValue<ushort>()); break;
            case SchemaType.Date: WholeNumberSerializer.Write(writer, jsonNode?.GetValue<ulong>()); break;
            case SchemaType.Guid: NativeSerializer.WriteNullableGuid(writer, jsonNode is null ? null : Guid.Parse(jsonNode.GetValue<string>())); break;
        }
    }

    // for tuple and record
    private static void SerializeRecordLike(BinaryWriter writer, JsonNode? jsonNode, bool isNullable, Schema schema)
    {
        // See bookmark 831853187 for all places where a record is serialized/deserialized.
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        EnsureSufficientStack();

        var valueSchemas = schema.IsTuple ? schema.SchemaArguments : schema.Members.Select(member => member.Schema).ToArray();

        if (isNullable)
        {
            if (jsonNode is null)
            {
                writer.Write(NativeWriter.NULL);

                return;
            }

            writer.Write(NativeWriter.NOT_NULL);
        }

        foreach (var (value, valueSchema) in ExpectArray(jsonNode, valueSchemas.Count).Zip(valueSchemas))
        {
            Serialize(writer, value, valueSchema);
        }
    }

    private static void SerializeUnion(BinaryWriter writer, JsonNode? jsonNode, Schema schema)
    {
        // See bookmark 628227999 for all places where a union is serialized/deserialized.

        if (schema.IsNullable && jsonNode is null)
        {
            IntSerializer.WriteNull(writer);

            return;
        }

        var parts = ExpectArray(jsonNode, 2);
        var unionId = ExpectNotNull(parts[0]).GetValue<int>();
        var unionNode = parts[1];
        IntSerializer.Write(writer, unionId);
        var recordSchema = schema.Members.First(member => member.Id == unionId).Schema;
        Serialize(writer, unionNode, recordSchema);
    }

    private static void SerializeArray(BinaryWriter writer, JsonNode? jsonNode, Schema schema)
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        if (jsonNode is null)
        {
            IntSerializer.WriteNull(writer);

            return;
        }

        var array = ExpectNotNull(jsonNode).AsArray();
        IntSerializer.Write(writer, array.Count);

        foreach (var element in array)
        {
            Serialize(writer, element, schema.SchemaArguments[0]);
        }
    }

    /// <summary>
    /// Reads a floating point number. Besides JSON numbers, the strings "NaN", "Infinity" and "-Infinity" are accepted
    /// because that is how <see cref="BonToJsonDeserializer"/> represents values that JSON numbers cannot represent.
    /// </summary>
    private static double GetDouble(JsonNode jsonNode)
    {
        if (jsonNode is JsonValue value)
        {
            if (value.TryGetValue<string>(out var text))
            {
                return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            // A node that was created from a float, instead of parsed from text, can only be read as a float.
            if (value.TryGetValue<float>(out var number) && !value.TryGetValue<double>(out _))
            {
                return number;
            }
        }

        return jsonNode.GetValue<double>();
    }

    /// <summary>
    /// Does the same as <see cref="NativeWriter.EnsureSufficientStack"/>, but JSON cannot refer to itself so the message is different.
    /// </summary>
    private static void EnsureSufficientStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new InvalidOperationException("The JSON is nested too deeply.");
        }
    }

    private static JsonArray ExpectArray(JsonNode? jsonNode, int count) => ExpectCount(ExpectNotNull(jsonNode).AsArray(), count);

    private static JsonNode ExpectNotNull(JsonNode? jsonNode) =>
        jsonNode ?? throw new InvalidOperationException("Expected a non-null value but found null.");

    private static JsonArray ExpectCount(JsonArray jsonArray, int count)
    {
        if (jsonArray.Count != count)
        {
            throw new InvalidOperationException($"Expected an array of length {count} but found an array of length {jsonArray.Count}.");
        }

        return jsonArray;
    }
}
