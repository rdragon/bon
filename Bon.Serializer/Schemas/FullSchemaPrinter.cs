namespace Bon.Serializer.Schemas;

/// <summary>
/// Prints schemas and layouts as classes in C# syntax.
/// </summary>
internal sealed class FullSchemaPrinter
{
    private readonly Queue<Schema> _yetToPrint = [];

    private readonly HashSet<string> _printedNames = [];

    /// <summary>
    /// Prints the class of the given schema and those of all its inner schemas, except for the classes that this printer has already printed.
    /// There is an empty line before every class.
    /// </summary>
    public string PrintNewClasses(Schema schema)
    {
        var output = new StringBuilder();
        EnqueueCustomSchemas(schema);

        while (_yetToPrint.TryDequeue(out var customSchema))
        {
            var name = LimitedSchemaPrinter.GetNameOfCustomSchema(customSchema);

            if (_printedNames.Add(name))
            {
                output.AppendLine();
                PrintClass(output, name, customSchema.Members);

                foreach (var member in customSchema.Members)
                {
                    EnqueueCustomSchemas(member.Schema);
                }
            }
        }

        return output.ToString();
    }

    private void EnqueueCustomSchemas(Schema schema)
    {
        if (schema.IsCustom)
        {
            _yetToPrint.Enqueue(schema);
            return;
        }

        foreach (var argument in schema.SchemaArguments)
        {
            EnqueueCustomSchemas(argument);
        }
    }

    /// <summary>
    /// Prints the given layouts with an empty line between them.
    /// </summary>
    /// <param name="typeNames">For each layout ID the names of the types to print above the layout.</param>
    // The name is Layout_1, although members refer to it as Record_1 or Union_1. A layout does not contain which of the two it is.
    public static string PrintLayouts(IEnumerable<Layout> layouts, ILookup<int, string>? typeNames = null)
    {
        var output = new StringBuilder();

        foreach (var layout in layouts)
        {
            if (output.Length > 0)
            {
                output.AppendLine();
            }

            if (typeNames?.Contains(layout.Id) == true)
            {
                output.AppendLine($"// {string.Join(", ", typeNames[layout.Id].Order(StringComparer.Ordinal))}");
            }

            PrintClass(output, $"Layout_{layout.Id}", layout.Members);
        }

        return output.ToString();
    }

    private static void PrintClass(StringBuilder output, string name, IReadOnlyList<SchemaMember> members)
    {
        output.AppendLine($"class {name}(");

        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i];
            var suffix = i < members.Count - 1 ? "," : "";
            output.AppendLine($"    {LimitedSchemaPrinter.PrintSingleLine(member.Schema)} Member_{member.Id}{suffix}");
        }

        output.AppendLine(");");
    }
}
