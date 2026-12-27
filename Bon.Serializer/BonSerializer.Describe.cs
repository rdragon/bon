namespace Bon.Serializer;

partial class BonSerializer
{
    public string DescribeKnownLayouts()
    {
        var builder = new StringBuilder();
        builder.AppendLine("// -------------");
        builder.AppendLine("// KNOWN LAYOUTS");
        builder.AppendLine("// -------------");
        builder.AppendLine();
        builder.AppendLine(new FullSchemaPrinter().Print(_layoutStore.Layouts));
        return builder.ToString();
    }

    public string DescribeKnownSchemas(Predicate<Schema>? filter = null)
    {
        var schemas = _schemaStore.Schemas.Where(pair => filter is null || filter(pair.Value));
        var builder = new StringBuilder();
        builder.AppendLine("// -------------");
        builder.AppendLine("// KNOWN SCHEMAS");
        builder.AppendLine("// -------------");
        builder.AppendLine();
        builder.AppendLine(new FullSchemaPrinter().Print(schemas));
        return builder.ToString();
    }

    public static string DescribeLayouts(byte[] layoutFile)
    {
        var store = new LayoutStore();
        var reader = new LayoutReader(store, new BinaryReader(new MemoryStream(layoutFile)), true);
        reader.ReadManyLayouts();
        return new FullSchemaPrinter().Print(store.Layouts);
    }

    /// <summary>
    /// Returns a description of the schema of the provided message.
    /// </summary>
    /// <param name="message">The message to describe the schema of.</param>
    /// <param name="fullSchema">
    /// Whether to also include all inner schemas found in the schema.
    /// If false then the description stops at custom schemas.
    /// Instead of their members, only their layout IDs are included.
    /// If true then the schemas are written in C# syntax (with class names including the schema type and layout ID).
    /// </param>
    public string DescribeSchema(byte[] message, bool fullSchema = true)
    {
        var reader = new BinaryReader(new MemoryStream(message));
        return DescribeSchema(ReadSchema(reader), fullSchema);
    }

    private static string DescribeSchema(Schema schema, bool fullSchema)
    {
        return fullSchema ? new FullSchemaPrinter().Print(schema) : LimitedSchemaPrinter.PrintSingleLine(schema);
    }

    /// <summary>
    /// Returns a description of the schema corresponding to the given type.
    /// </summary>
    /// <param name="fullSchema">
    /// Whether to also include all inner schemas found in the schema.
    /// If false then the description stops at custom schemas.
    /// Instead of their members, only their layout IDs are included.
    /// If true then the schemas are written in C# syntax (with class names including the schema type and layout ID).
    /// </param>
    public string DescribeSchema<T>(bool fullSchema = true) => DescribeSchema(_schemaStore.GetOrAddSchema(typeof(T)), fullSchema);

    /// <summary>
    /// Returns a description of the header of the provided message.
    /// </summary>
    /// <param name="message">The message to describe the header of.</param>
    /// <param name="multiLineFormatting">Whether to write the schema in a multi-line format.</param>
    public string DescribeHeader(byte[] message, bool multiLineFormatting = false)
    {
        var reader = new BinaryReader(new MemoryStream(message));
        var schema = ReadSchema(reader);
        var schemaBytes = message[..(int)reader.BaseStream.Position];
        var builder = new StringBuilder();
        builder.AppendLine("Header");
        builder.AppendLine("Length       " + schemaBytes.Length);
        builder.AppendLine("Hexadecimal  " + schemaBytes.ToHexString());

        if (multiLineFormatting)
        {
            builder.AppendLine("Formatted");
            builder.AppendLine("{");
            builder.Append(LimitedSchemaPrinter.PrintMultiLine(schema, "    "));
            builder.AppendLine("}");
        }
        else
        {
            builder.AppendLine("Formatted    " + LimitedSchemaPrinter.PrintSingleLine(schema));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Returns a description of the body of the provided message.
    /// </summary>
    public string DescribeBody(byte[] message)
    {
        var reader = new BinaryReader(new MemoryStream(message));
        ReadSchema(reader);
        var body = message[(int)reader.BaseStream.Position..];
        var builder = new StringBuilder();
        builder.AppendLine("Body");
        builder.AppendLine("Length       " + body.Length);
        builder.AppendLine("Hexadecimal  " + body.ToHexString());
        return builder.ToString();
    }
}
