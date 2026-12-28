namespace Bon.Serializer.Schemas;

// Used by source generated code.
partial class Schema
{
    public static Schema Create(
        SchemaType schemaType,
        IReadOnlyList<Schema>? schemaArguments = null,
        int layoutId = 0,
        IReadOnlyList<SchemaMember>? members = null)
    {
        return new Schema
        {
            SchemaType = schemaType,
            SchemaArguments = schemaArguments ?? [],
            LayoutId = layoutId,
            Members = members ?? []
        };
    }

    /// <summary>
    /// Sets the members of the schema. The IDs and schemas are separate lists, because creating every <see cref="SchemaMember"/> in the
    /// generated code would make the creation of the first serializer much slower. That code is compiled at that moment and it can be large.
    /// </summary>
    public void SetMembers(ReadOnlySpan<int> memberIds, Schema[] schemas)
    {
        var members = new SchemaMember[schemas.Length];

        for (int i = 0; i < members.Length; i++)
        {
            members[i] = new SchemaMember(memberIds[i], schemas[i]);
        }

        Members = members;
    }

    public static Schema String { get; } = Create(SchemaType.String);
    public static Schema Byte { get; } = Create(SchemaType.Byte);
    public static Schema SByte { get; } = Create(SchemaType.SByte);
    public static Schema Short { get; } = Create(SchemaType.Short);
    public static Schema UShort { get; } = Create(SchemaType.UShort);
    public static Schema Int { get; } = Create(SchemaType.Int);
    public static Schema UInt { get; } = Create(SchemaType.UInt);
    public static Schema Long { get; } = Create(SchemaType.Long);
    public static Schema ULong { get; } = Create(SchemaType.ULong);
    public static Schema Float { get; } = Create(SchemaType.Float);
    public static Schema Double { get; } = Create(SchemaType.Double);
    public static Schema NullableDecimal { get; } = Create(SchemaType.NullableDecimal);
    public static Schema WholeNumber { get; } = Create(SchemaType.WholeNumber);
    public static Schema SignedWholeNumber { get; } = Create(SchemaType.SignedWholeNumber);
    public static Schema FractionalNumber { get; } = Create(SchemaType.FractionalNumber);
    public static Schema Char { get; } = Create(SchemaType.Char);
    public static Schema Date { get; } = Create(SchemaType.Date);
    public static Schema Guid { get; } = Create(SchemaType.Guid);
    public static Schema ByteArray { get; } = Create(SchemaType.Array, [Byte]);

    public static Schema GetNativeSchema(SchemaType schemaType)
    {
        return schemaType switch
        {
            SchemaType.String => String,
            SchemaType.Byte => Byte,
            SchemaType.SByte => SByte,
            SchemaType.Short => Short,
            SchemaType.UShort => UShort,
            SchemaType.Int => Int,
            SchemaType.UInt => UInt,
            SchemaType.Long => Long,
            SchemaType.ULong => ULong,
            SchemaType.Float => Float,
            SchemaType.Double => Double,
            SchemaType.NullableDecimal => NullableDecimal,
            SchemaType.WholeNumber => WholeNumber,
            SchemaType.SignedWholeNumber => SignedWholeNumber,
            SchemaType.FractionalNumber => FractionalNumber,
            SchemaType.Char => Char,
            SchemaType.Date => Date,
            SchemaType.Guid => Guid,
        };
    }
}
