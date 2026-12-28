namespace Bon.Serializer.Deserialization;

internal sealed class SkipperStore
{
    private const byte NULL = NativeSerializer.NULL;

    /// <summary>
    /// Contains for each native schema type a method that skips a value.
    /// </summary>
    public Dictionary<SchemaType, Action<BonInput>> NativeSkippers { get; } = [];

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
        var skipElement = GetSkipper(schema.SchemaArguments[0]);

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

            var skip = skippers[id];
            skip(input);
        };
    }
}
