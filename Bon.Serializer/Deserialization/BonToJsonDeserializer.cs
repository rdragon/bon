using System.Globalization;
using System.Text.Json.Nodes;

namespace Bon.Serializer.Deserialization;

internal static class BonToJsonDeserializer
{
    public static JsonNode? Deserialize(BonReader reader, Schema schema)
    {
        return schema switch
        {
            { IsNative: true } => DeserializeNative(reader, schema),
            { IsUnion: true } => DeserializeUnion(reader, schema),
            { IsArray: true } => DeserializeArray(reader, schema),
            _ => DeserializeRecordLike(reader, schema),
        };
    }

    private static JsonValue? DeserializeNative(BonReader reader, Schema schema)
    {
        return schema.SchemaType switch
        {
            SchemaType.String => JsonValue.Create(NativeSerializer.ReadString(reader)),
            SchemaType.Byte => JsonValue.Create(NativeSerializer.ReadByte(reader)),
            SchemaType.SByte => JsonValue.Create(NativeSerializer.ReadSByte(reader)),
            SchemaType.Short => JsonValue.Create(NativeSerializer.ReadShort(reader)),
            SchemaType.UShort => JsonValue.Create(NativeSerializer.ReadUShort(reader)),
            SchemaType.Int => JsonValue.Create(NativeSerializer.ReadInt(reader)),
            SchemaType.UInt => JsonValue.Create(NativeSerializer.ReadUInt(reader)),
            SchemaType.Long => JsonValue.Create(NativeSerializer.ReadLong(reader)),
            SchemaType.ULong => JsonValue.Create(NativeSerializer.ReadULong(reader)),
            SchemaType.Float => CreateFloatingPoint(NativeSerializer.ReadFloat(reader)),
            SchemaType.Double => CreateFloatingPoint(NativeSerializer.ReadDouble(reader)),
            // The text of a decimal zero never has a minus sign, so -0.00 becomes 0.00. Accepted, because these are equal.
            SchemaType.NullableDecimal => JsonValue.Create(NativeSerializer.ReadNullableDecimal(reader)),

            SchemaType.WholeNumber => JsonValue.Create(WholeNumberSerializer.Read(reader)),
            SchemaType.SignedWholeNumber => JsonValue.Create(WholeNumberSerializer.ReadSigned(reader)),
            SchemaType.FractionalNumber => FractionalNumberSerializer.Read(reader) is { } number ? CreateFloatingPoint(number) : null,
            // The character code is used, because a JSON string cannot represent half of a surrogate pair.
            SchemaType.Char => JsonValue.Create((ushort?)NativeSerializer.ReadNullableChar(reader)),
            SchemaType.Date => JsonValue.Create(WholeNumberSerializer.Read(reader)),
            SchemaType.Guid => JsonValue.Create(NativeSerializer.ReadNullableGuid(reader)?.ToString()),
        };
    }

    /// <summary>
    /// JSON numbers cannot represent NaN or infinity (writing them to a JSON string throws), so these values are
    /// represented by the strings "NaN", "Infinity" and "-Infinity". <see cref="JsonToBonSerializer"/> reads them back.
    /// </summary>
    private static JsonValue CreateFloatingPoint(double value) =>
        double.IsFinite(value) ? JsonValue.Create(value) : JsonValue.Create(value.ToString(CultureInfo.InvariantCulture))!;

    private static JsonValue CreateFloatingPoint(float value) =>
        float.IsFinite(value) ? JsonValue.Create(value) : JsonValue.Create(value.ToString(CultureInfo.InvariantCulture))!;

    private static JsonArray? DeserializeRecordLike(BonReader reader, Schema schema)
    {
        // See bookmark 831853187 for all places where a record is serialized/deserialized.
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        BonReader.EnsureSufficientStack();

        if (schema.IsNullable)
        {
            if (reader.ReadByte() == NativeSerializer.NULL)
            {
                return null;
            }
        }

        // Nothing is allocated for members that have not been read yet. Otherwise a small message with a recursive record that has
        // thousands of members could take up hundreds of megabytes.
        var array = new JsonArray();

        foreach (var valueSchema in schema.GetValueSchemas())
        {
            array.Add(Deserialize(reader, valueSchema));
        }

        return array;
    }

    private static JsonArray? DeserializeUnion(BonReader reader, Schema schema)
    {
        // See bookmark 628227999 for all places where a union is serialized/deserialized.

        if (IntSerializer.Read(reader) is not int id)
        {
            return null;
        }

        var recordSchema = schema.FindMemberSchema(id) ??
            throw new DeserializationFailedException($"Unknown union ID {id}.");

        var contents = DeserializeRecordLike(reader, recordSchema);

        return [id, contents];
    }

    private static JsonArray? DeserializeArray(BonReader reader, Schema schema)
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        if (IntSerializer.ReadCount(reader) is not int count)
        {
            return null;
        }

        var array = new JsonArray();

        for (var i = 0; i < count; i++)
        {
            array.Add(Deserialize(reader, schema.SchemaArguments[0]));
        }

        return array;
    }
}
