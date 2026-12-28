namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// Serializes a value to a byte array.
    /// </summary>
    public byte[] Serialize<T>(T value, BonSerializerOptions? options = null)
    {
        using var writer = new BonWriter();
        Serialize(writer, value, options);

        return writer.ToArray();
    }

    /// <summary>
    /// Serializes a value to a stream.
    /// </summary>
    public void Serialize<T>(Stream stream, T value, BonSerializerOptions? options = null)
    {
        using var writer = new BonWriter(stream);
        Serialize(writer, value, options);
        writer.Flush();
    }

    private void Serialize<T>(BonWriter writer, T value, BonSerializerOptions? options)
    {
        var includeHeader = options?.IncludeHeader != false;

        if (options?.AllowSchemaTypeOptimization != false && TopLevelNumberWriter.TryWrite(writer, value, includeHeader))
        {
            return;
        }

        var writeValue = _writerStore.GetWriter<T>();

        if (includeHeader)
        {
            WriteSchema(writer, typeof(T));
        }

        writeValue(writer, value);
    }

    private void WriteSchema(BonWriter writer, Type type)
    {
        WriteSchema(writer, _schemaStore.GetOrAddSchema(type));
    }

    private static void WriteSchema(BonWriter writer, Schema schema)
    {
        new LayoutWriter(writer).WriteSchema(schema);
    }
}
