using System.Buffers;
using System.Runtime.CompilerServices;

namespace Bon.Serializer;

partial class BonSerializer
{
    /// <summary>
    /// Serializes a value to a byte array.
    /// </summary>
    public byte[] Serialize<T>(T value) => Serialize(value, null);

    internal byte[] Serialize<T>(T value, WriteOptions? options)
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
    // Without the attribute a call with a stream that is also an IBufferWriter<byte> would be ambiguous and not compile.
    [OverloadResolutionPriority(1)]
    public void Serialize<T>(Stream stream, T value) => Serialize(stream, value, null);

    [OverloadResolutionPriority(1)]
    internal void Serialize<T>(Stream stream, T value, WriteOptions? options)
    {
        var writer = BonWriter.Rent(stream);
        Serialize(writer, value, options);
        writer.Flush();
        BonWriter.Return(writer);
    }

    /// <summary>
    /// Serializes a value to a buffer writer, for example an <see cref="ArrayBufferWriter{T}"/> or a PipeWriter.
    /// The message is written after the value has been serialized, so nothing is written if serializing the value fails.
    /// This does not flush the buffer writer. For a PipeWriter, call FlushAsync afterwards, otherwise the message is not sent.
    /// </summary>
    public void Serialize<T>(IBufferWriter<byte> bufferWriter, T value) => Serialize(bufferWriter, value, null);

    internal void Serialize<T>(IBufferWriter<byte> bufferWriter, T value, WriteOptions? options)
    {
        var writer = BonWriter.Rent();
        Serialize(writer, value, options);

        // Writing the values directly to the memory of the buffer writer would avoid this copy, which would be faster for large
        // messages. It is not done because it would make the code that writes every value more complex, also for the other overloads.
        writer.CopyTo(bufferWriter);
        BonWriter.Return(writer);
    }

    private void Serialize<T>(BonWriter writer, T value, WriteOptions? options)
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
}
