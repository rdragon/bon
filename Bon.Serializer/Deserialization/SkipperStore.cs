namespace Bon.Serializer.Deserialization;

internal sealed class SkipperStore
{
    private const byte NULL = NativeSerializer.NULL;

    /// <summary>
    /// Contains for each native schema type a method that skips a value.
    /// </summary>
    public Dictionary<SchemaType, Action<BonInput>> NativeSkippers { get; } = [];

    /// <summary>
    /// Contains the number of bytes of a value for each schema type for which this is always the same.
    /// </summary>
    public Dictionary<SchemaType, int> NumberSizes { get; } = [];

    /// <summary>
    /// Returns a method that reads binary data formatted according to the schema and throws away the result.
    /// </summary>
    public Action<BonInput> GetSkipper(Schema schema)
    {
        return schema switch
        {
            { IsArray: true } => GetArraySkipper(schema),
            { IsNative: true } => NativeSkippers[schema.SchemaType],
            { IsUnion: true } => GetUnionSkipper(schema),
            _ => GetRecordLikeSkipper(schema),
        };
    }

    private Action<BonInput> GetArraySkipper(Schema schema)
    {
        var elementSchema = schema.SchemaArguments[0];

        if (NumberSizes.TryGetValue(elementSchema.SchemaType, out var size))
        {
            return (BonInput input) => input.Reader.Skip((long)size * (IntSerializer.ReadCount(input.Reader) ?? 0));
        }

        var skipElement = GetSkipper(elementSchema);

        return (BonInput input) =>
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

        return (BonInput input) =>
        {
            if (schema.IsNullable && input.Reader.ReadByte() == NULL)
            {
                return;
            }

            BonReader.EnsureSufficientStack();
            skippers ??= schema.GetValueSchemas().Select(GetSkipper).ToArray();

            foreach (var skipper in skippers)
            {
                skipper(input);
            }
        };
    }

    private Action<BonInput> GetUnionSkipper(Schema schema)
    {
        var skippers = schema.Members.ToDictionary(member => member.Id, member => GetSkipper(member.Schema));

        return (BonInput input) =>
        {
            if (IntSerializer.Read(input.Reader) is not int id)
            {
                return;
            }

            if (!skippers.TryGetValue(id, out var skip))
            {
                throw new DeserializationFailedException($"Unknown union ID {id}.");
            }

            skip(input);
        };
    }
}
