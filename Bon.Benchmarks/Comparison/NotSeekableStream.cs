namespace Bon.Benchmarks.Comparison;

/// <summary>
/// Behaves like for example a network stream or a <see cref="System.IO.Compression.GZipStream"/>, but takes almost no time itself.
/// This does not derive from <see cref="MemoryStream"/>, because the methods that read a span are slow in derived classes.
/// </summary>
internal sealed class NotSeekableStream(MemoryStream stream) : Stream
{
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => stream.Read(buffer, offset, count);
    public override int Read(Span<byte> buffer) => stream.Read(buffer);
    public override int ReadByte() => stream.ReadByte();

    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
