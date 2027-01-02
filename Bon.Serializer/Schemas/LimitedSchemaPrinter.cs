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

    public static string PrintSchemaType(SchemaType schemaType)
    {
        var text = schemaType switch
        {
            SchemaType.NullableDecimal => "decimal",
            SchemaType.Date => "DateOnly",
            _ => schemaType.ToString(),
        };

        var suffix = schemaType.IsNullable() ? "?" : "";

        return IsKeyword(schemaType) ? text.ToLowerInvariant() + suffix : text + suffix;
    }

    /// <summary>
    /// Whether the native schema type is printed as a C# keyword, such as <c>int</c>. The others are printed as the name of a .NET type,
    /// or as their own name if they stand for several types.
    /// </summary>
    private static bool IsKeyword(SchemaType schemaType)
    {
        return schemaType is not (SchemaType.WholeNumber or SchemaType.SignedWholeNumber or SchemaType.FractionalNumber or
            SchemaType.Date or SchemaType.Guid);
    }

    /// <summary>
    /// Returns a name that is the same for the nullable and the non-nullable version of the schema.
    /// </summary>
    public static string GetNameOfCustomSchema(Schema schema) => $"{(schema.IsUnion ? "Union" : "Record")}_{schema.LayoutId}";
}
