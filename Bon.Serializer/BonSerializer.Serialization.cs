namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// Serializes a value to a byte array.
    /// </summary>
    public byte[] Serialize<T>(T value, BonSerializerOptions? options = null)
    {
        var writer = BonWriter.Rent();
        Serialize(writer, value, options);
        var bytes = writer.ToArray();
        BonWriter.Return(writer);

        return bytes;
    }

    /// <summary>
    /// Serializes a value to a stream.
    /// </summary>
    public void Serialize<T>(Stream stream, T value, BonSerializerOptions? options = null)
    {
        var writer = BonWriter.Rent(stream);
        Serialize(writer, value, options);
        writer.Flush();
        BonWriter.Return(writer);
    }

    private void Serialize<T>(BonWriter writer, T value, BonSerializerOptions? options)
    {
        var includeHeader = options?.IncludeHeader != false;

        if (options?.AllowSchemaTypeOptimization != false && TopLevelNumberWriter.TryWrite(writer, value, includeHeader))
        {
            return;
        }

        var format = _messageFormatStore.Get<T>();
        var writeValue = format.Write ??= _writerStore.GetWriter<T>();

        if (includeHeader)
        {
            writer.Write(format.Header);
        }

        writeValue(writer, value);
    }

    private static void WriteSchema(BonWriter writer, Schema schema)
    {
        new LayoutWriter(writer).WriteSchema(schema);
    }
}
