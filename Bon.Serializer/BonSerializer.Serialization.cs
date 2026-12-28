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
        var (writeValue, topLevelNumberType) = _writerStore.GetWriter<T>();

        if (options?.AllowSchemaTypeOptimization != false && topLevelNumberType != TopLevelNumberType.None)
        {
            var output = new BonOutput(writer, options);
            TopLevelNumberWriter.GetWriter<T>(topLevelNumberType)(output, value);
            return;
        }

        if (options?.IncludeHeader != false)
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
