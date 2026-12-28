namespace Bon.Serializer.Deserialization;

internal sealed class SkipperStore(DeserializerStore deserializerStore) : IUseReflection
{
    private const byte NULL = NativeSerializer.NULL;

    /// <summary>
    /// Returns a method that reads binary data formatted according to the schema and throws away the result.
    /// </summary>
    public Action<BonInput> GetSkipper(Schema schema)
    {
        return schema switch
        {
            { IsArray: true } => GetArraySkipper(schema),
            { IsNative: true } => GetNativeSkipper(schema),
            { IsTuple2: true } => GetTuple2Skipper(schema),
            { IsTuple3: true } => GetTuple3Skipper(schema),
            { IsRecord: true } => GetRecordSkipper(schema),
            { IsUnion: true } => GetUnionSkipper(schema),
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

    private Action<BonInput> GetTuple2Skipper(Schema schema)
    {
        var skipItem1 = GetSkipper(schema.SchemaArguments[0]);
        var skipItem2 = GetSkipper(schema.SchemaArguments[1]);
        var isNullable = schema.IsNullable;

        return (BonInput input) =>
        {
            if (isNullable && input.Reader.ReadByte() == NULL)
            {
                return;
            }

            skipItem1(input);
            skipItem2(input);
        };
    }

    private Action<BonInput> GetTuple3Skipper(Schema schema)
    {
        var skipItem1 = GetSkipper(schema.SchemaArguments[0]);
        var skipItem2 = GetSkipper(schema.SchemaArguments[1]);
        var skipItem3 = GetSkipper(schema.SchemaArguments[2]);
        var isNullable = schema.IsNullable;

        return (BonInput input) =>
        {
            if (isNullable && input.Reader.ReadByte() == NULL)
            {
                return;
            }

            skipItem1(input);
            skipItem2(input);
            skipItem3(input);
        };
    }

    private Action<BonInput> GetNativeSkipper(Schema schema) => deserializerStore.GetNativeSkipper(schema.SchemaType);

    private Action<BonInput> GetRecordSkipper(Schema schema)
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
            skippers ??= schema.Members.Select(member => GetSkipper(member.Schema)).ToArray();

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
