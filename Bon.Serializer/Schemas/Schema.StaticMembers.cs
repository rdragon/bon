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
    /// Creates all schemas of the generated code. The schemas are described by numbers and not by code, because the JIT compiler would need
    /// a lot of time for that code when the first serializer is created.
    ///
    /// For each schema the data contains the schema type, the layout ID, the number of members, and for each member its ID and schema.
    /// The schema of a member is the index of a schema in the result, or minus the schema type if it is a native schema.
    /// The schema arguments of an array or tuple are described in the same way as members, with ID 0.
    /// </summary>
    public static Schema[] CreateMany(ReadOnlySpan<int> data)
    {
        var schemas = new List<Schema>();

        for (var i = 0; i < data.Length; i += 3 + 2 * data[i + 2])
        {
            schemas.Add(Create((SchemaType)data[i], layoutId: data[i + 1]));
        }

        // The schemas can refer to each other, so the members are added when all schemas exist.
        foreach (var schema in schemas)
        {
            var members = new SchemaMember[data[2]];
            data = data[3..];

            for (var i = 0; i < members.Length; i++)
            {
                var number = data[2 * i + 1];
                members[i] = new SchemaMember(data[2 * i], number < 0 ? GetNativeSchema((SchemaType)(-number)) : schemas[number]);
            }

            data = data[(2 * members.Length)..];

            if (schema.IsCustom)
            {
                schema.Members = members;
            }
            else
            {
                schema.SchemaArguments = Array.ConvertAll(members, member => member.Schema);
            }
        }

        return [.. schemas];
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
