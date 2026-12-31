namespace Bon.Serializer.Deserialization;

internal sealed class SkipperStore
{
    private const byte NULL = NativeSerializer.NULL;

    /// <summary>
    /// The skippers of all records and unions that have been skipped.
    /// Every reference to a layout uses the same skipper. Otherwise a small message that contains the layouts itself could take up
    /// gigabytes, because it can refer thousands of times to a layout with thousands of members.
    /// </summary>
    private readonly ConcurrentDictionary<Schema, Action<BonInput>> _customSkippers = new();

    /// <summary>
    /// Returns a method that reads binary data formatted according to the schema and throws away the result.
    /// </summary>
    public Action<BonInput> GetSkipper(Schema schema)
    {
        return schema switch
        {
            { IsArray: true } => GetArraySkipper(schema),
            { IsNative: true } => GetNativeSkipper(schema.SchemaType),
            { IsUnion: true } => _customSkippers.GetOrAdd(schema, GetUnionSkipper),
            { IsRecord: true } => _customSkippers.GetOrAdd(schema, GetRecordLikeSkipper),
            _ => GetRecordLikeSkipper(schema),
        };
    }

    private static Action<BonInput> GetNativeSkipper(SchemaType schemaType)
    {
        if (TryGetNumberSize(schemaType) is int size)
        {
            return input => input.Reader.Skip(size);
        }

        // Bookmark 659516266 (native serialization)
        // Every native schema type should be listed here or at TryGetNumberSize.
        return schemaType switch
        {
            SchemaType.String => static input => NativeSerializer.SkipString(input.Reader),
            SchemaType.NullableDecimal => static input => NativeSerializer.ReadNullableDecimal(input.Reader),
            SchemaType.WholeNumber => static input => WholeNumberSerializer.Read(input.Reader),
            SchemaType.SignedWholeNumber => static input => WholeNumberSerializer.ReadSigned(input.Reader),
            SchemaType.FractionalNumber => static input => FractionalNumberSerializer.Read(input.Reader),
            SchemaType.Char => static input => NativeSerializer.ReadNullableChar(input.Reader),
            SchemaType.Date => static input => NativeSerializer.ReadNullableDateOnly(input.Reader),
            SchemaType.Guid => static input => NativeSerializer.ReadNullableGuid(input.Reader),
            _ => throw new ArgumentOutOfRangeException(nameof(schemaType), schemaType, null),
        };
    }

    /// <summary>
    /// Returns the number of bytes of a value if this is always the same.
    /// </summary>
    private static int? TryGetNumberSize(SchemaType schemaType) => schemaType switch
    {
        SchemaType.Byte or SchemaType.SByte => 1,
        SchemaType.Short or SchemaType.UShort => 2,
        SchemaType.Int or SchemaType.UInt or SchemaType.Float => 4,
        SchemaType.Long or SchemaType.ULong or SchemaType.Double => 8,
        _ => null,
    };

    private Action<BonInput> GetArraySkipper(Schema schema)
    {
        var elementSchema = schema.SchemaArguments[0];

        if (TryGetNumberSize(elementSchema.SchemaType) is int size)
        {
            return input => input.Reader.Skip((long)size * (IntSerializer.ReadCount(input.Reader) ?? 0));
        }

        var skipElement = GetSkipper(elementSchema);

        return input =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return;
            }

            for (var i = 0; i < count; i++)
            {
                skipElement(input);
            }
        };
    }

    // For a tuple or record.
    private Action<BonInput> GetRecordLikeSkipper(Schema schema)
    {
        // Created on first use, because a record can be recursive.
        Action<BonInput>[]? skippers = null;

        return input =>
        {
            if (schema.IsNullable && input.Reader.ReadByte() == NULL)
            {
                return;
            }

            BonReader.EnsureSufficientStack();
            skippers ??= [.. schema.GetValueSchemas().Select(GetSkipper)];

            foreach (var skipper in skippers)
            {
                skipper(input);
            }
        };
    }

    private Action<BonInput> GetUnionSkipper(Schema schema)
    {
        Action<BonInput>[] skippers = [.. schema.Members.Select(member => GetSkipper(member.Schema))];

        return input =>
        {
            if (IntSerializer.Read(input.Reader) is not int id)
            {
                return;
            }

            var index = schema.FindMemberIndex(id);

            if (index < 0)
            {
                throw new DeserializationFailedException($"Unknown union ID {id}.");
            }

            skippers[index](input);
        };
    }
}
