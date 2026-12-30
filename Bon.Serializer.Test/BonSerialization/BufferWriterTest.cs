using System.Buffers;

namespace Bon.Serializer.Test.BonSerialization;

public sealed class BufferWriterTest : BonSerializerTestBase
{
    [Fact] public void WriteInt() => Check(12345);
    [Fact] public void WriteClass() => Check(Dog);
    [Fact] public void WriteNull() => Check<string?>(null);
    [Fact] public void WriteWithoutHeader() => Check(Dog, new BonSerializerOptions { IncludeHeader = false });

    /// <summary>
    /// The messages are both smaller and larger than the buffers of the <see cref="BonWriter"/> and the buffer writer.
    /// </summary>
    [Theory]
    [InlineData(100)]
    [InlineData(10_000)]
    [InlineData(1_000_000)]
    public void WriteBytes(int length) => Check(Enumerable.Range(0, length).Select(i => (byte)i).ToArray());

    /// <summary>
    /// The bytes before the exception do not fit in the initial buffer of the <see cref="BonWriter"/>.
    /// </summary>
    [Fact]
    public void NothingIsWrittenAfterException()
    {
        var bufferWriter = new ArrayBufferWriter<byte>();
        WithCallback[] value =
        [
            new() { GetBytes = () => new byte[10_000] },
            new() { GetBytes = () => throw new NotSupportedException() },
        ];

        Assert.Throws<NotSupportedException>(() => BonSerializer.Serialize(bufferWriter, value));
        Assert.Equal(0, bufferWriter.WrittenCount);
    }

    /// <summary>
    /// The overload for streams is used. Mainly tests that the call compiles.
    /// </summary>
    [Fact]
    public void StreamThatIsAlsoBufferWriter()
    {
        var stream = new BufferWriterStream();
        BonSerializer.Serialize(stream, Dog);

        Assert.Equal(BonSerializer.Serialize(Dog), stream.ToArray());
    }

    private void Check<T>(T value, BonSerializerOptions? options = null)
    {
        var message = BonSerializer.Serialize(value, options);
        var bufferWriter = new ArrayBufferWriter<byte>();
        var smallBlocksWriter = new SmallBlocksWriter();

        // The second message comes after the first one.
        for (var i = 0; i < 2; i++)
        {
            BonSerializer.Serialize(bufferWriter, value, options);
            BonSerializer.Serialize(smallBlocksWriter, value, options);
        }

        Assert.Equal([.. message, .. message], bufferWriter.WrittenSpan.ToArray());
        Assert.Equal([.. message, .. message], smallBlocksWriter.Bytes.ToArray());
    }

    private sealed class BufferWriterStream : MemoryStream, IBufferWriter<byte>
    {
        public void Advance(int count) => throw new NotSupportedException();
        public Memory<byte> GetMemory(int sizeHint = 0) => throw new NotSupportedException();
        public Span<byte> GetSpan(int sizeHint = 0) => throw new NotSupportedException();
    }

    /// <summary>
    /// Returns blocks that are too small for most messages, like for example a PipeWriter can do.
    /// </summary>
    private sealed class SmallBlocksWriter : IBufferWriter<byte>
    {
        private byte[] _block = [];

        public List<byte> Bytes { get; } = [];

        public void Advance(int count) => Bytes.AddRange(_block.AsSpan(0, count));
        public Memory<byte> GetMemory(int sizeHint = 0) => _block = new byte[Math.Max(sizeHint, 7)];
        public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
    }
}
