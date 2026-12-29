namespace Bon.Serializer.Schemas;

/// <summary>
/// Prints schemas but stops at custom schemas.
/// Prints schema types, schema arguments and layout IDs.
/// Instead of the members of a custom schema, only its layout ID is printed.
/// </summary>
internal static class LimitedSchemaPrinter
{
    /// <summary>
    /// Prints the schema using a single line format.
    /// Prints schema types, schema arguments and layout IDs.
    /// Instead of the members of a custom schema, only its layout ID is printed.
    /// </summary>
    public static string PrintSingleLine(Schema schema)
    {
        var suffix = schema.IsNullable ? "?" : "";

        return schema switch
        {
            { IsNative: true } => PrintSchemaType(schema.SchemaType),
            { IsArray: true } => $"{PrintSingleLine(schema.SchemaArguments[0])}[]{suffix}",
            { IsTuple: true } => $"({string.Join(", ", schema.SchemaArguments.Select(PrintSingleLine))}){suffix}",
            { IsCustom: true } => GetNameOfCustomSchema(schema) + suffix,
        };
    }

    /// <summary>
    /// Prints the schema using a multi-line format.
    /// Prints schema types, schema arguments and layout IDs.
    /// Instead of the members of a custom schema, only its layout ID is printed.
    /// </summary>
    public static string PrintMultiLine(Schema schema, string indentation = "")
    {
        var output = new StringBuilder();

        Add(schema, indentation);

        void Add(Schema schema, string indentation)
        {
            var suffix = schema.IsCustom ? $"_{schema.LayoutId}" : "";
            output.AppendLine($"{indentation}{schema.SchemaType}{suffix}");

            foreach (var schemaArgument in schema.SchemaArguments)
            {
                Add(schemaArgument, indentation + "    ");
            }
        }

        return output.ToString();
    }

    public static string PrintSchemaType(SchemaType schemaType)
    {
        var text = schemaType == SchemaType.NullableDecimal ? "decimal" : schemaType.ToString();
        var suffix = schemaType.IsNullable() ? "?" : "";

        return IsSpecialNativeType(schemaType) ? text + suffix : text.ToLowerInvariant() + suffix;
    }

    /// <summary>
    /// Whether the schema type does not have the name of a C# type.
    /// </summary>
    public static bool IsSpecialNativeType(SchemaType schemaType)
    {
        return schemaType is SchemaType.WholeNumber or SchemaType.SignedWholeNumber or SchemaType.FractionalNumber;
    }

    /// <summary>
    /// Returns a name that is the same for the nullable and the non-nullable version of the schema.
    /// </summary>
    public static string GetNameOfCustomSchema(Schema schema) => $"{(schema.IsUnion ? "Union" : "Record")}_{schema.LayoutId}";
}
