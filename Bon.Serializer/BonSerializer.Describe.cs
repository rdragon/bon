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
        var reader = new LayoutReader(store, new BonReader(layoutFile));
        reader.ReadManyLayouts();
        return new FullSchemaPrinter().Print(store.Layouts);
    }

    /// <summary>
    /// Returns a description of all messages in the array, which are read one after the other until the end. Shows for each message the
    /// header, the length of the body, the type, the value, and the classes that the type refers to, except for the ones that were already
    /// shown for an earlier message.
    /// If a message cannot be read then no exception is thrown. The description then ends with the part that could be read and the error,
    /// because it is not known where the next message starts. If the header cannot be read then only the error is shown for that message.
    /// Call <see cref="LoadLatestLayoutsAsync"/> first to make sure that layouts that were added to the storage
    /// by other serializers are known.
    /// </summary>
    public string Describe(byte[] messages)
    {
        var reader = new BonReader(messages);
        var output = new StringBuilder();

        // The layout IDs in a self-contained message only have a meaning inside its own header, so there is a printer for every such header.
        // The empty key is for all messages that refer to the layout file.
        var schemaPrinters = new Dictionary<string, FullSchemaPrinter>();

        string? error = null;

        while (error is null && reader.RemainingCount > 0)
        {
            if (output.Length > 0)
            {
                output.AppendLine().AppendLine("----------------------------------------").AppendLine();
            }

            var start = GetPosition();
            Schema schema = null!;
            error = TryRead(() => schema = ReadSchema(reader));

            if (error is not null)
            {
                break;
            }

            var bodyStart = GetPosition();
            var header = messages[start..bodyStart].ToHexString();
            output.AppendLine($"Header  {bodyStart - start} bytes  {header}");
            var bodyLengthIndex = output.Length;
            output.AppendLine($"Type    {LimitedSchemaPrinter.PrintSingleLine(schema)}");
            output.AppendLine();
            error = TryRead(() => new BodyPrinter(reader, output).Print(schema));
            output.AppendLine();

            // The length is only known after the body has been read. After an error it is the number of bytes that were read.
            output.Insert(bodyLengthIndex, $"Body    {GetPosition() - bodyStart} bytes{Environment.NewLine}");

            var key = messages[start] == LayoutReader.SelfContainedMarker ? header : "";

            if (!schemaPrinters.TryGetValue(key, out var schemaPrinter))
            {
                schemaPrinters.Add(key, schemaPrinter = new FullSchemaPrinter());
            }

            output.Append(schemaPrinter.PrintNewClasses(schema));

            if (error is not null)
            {
                output.AppendLine();
            }
        }

        if (error is not null)
        {
            output.AppendLine($"Error   {error}");
        }

        return output.ToString();

        int GetPosition() => messages.Length - (int)reader.RemainingCount!;

        static string? TryRead(Action read)
        {
            try
            {
                read();
                return null;
            }
            catch (Exception exception) when (exception is EndOfStreamException or DeserializationFailedException)
            {
                return exception.Message;
            }
        }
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
    public string DescribeSchema<T>(bool fullSchema = true)
    {
        var schema = _schemaStore.GetOrAddSchema(typeof(T));

        return fullSchema ? new FullSchemaPrinter().Print(schema) : LimitedSchemaPrinter.PrintSingleLine(schema);
    }
}
