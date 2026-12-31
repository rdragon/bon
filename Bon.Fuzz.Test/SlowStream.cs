namespace Bon.Fuzz.Test;

/// <summary>
/// A stream that usually returns fewer bytes than were asked for, like a network stream.
/// </summary>
internal sealed class SlowStream(byte[] bytes, bool canSeek, Random random) : Stream
{
    private int _position;

    public override bool CanRead => true;
    public override bool CanSeek => canSeek;
    public override bool CanWrite => false;
    public override long Length => canSeek ? bytes.Length : throw new NotSupportedException();

    public override long Position
    {
        get => canSeek ? _position : throw new NotSupportedException();
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var maxCount = random.Next(3) == 0 ? random.Next(1, 8) : random.Next(1, 3000);
        var count = Math.Min(maxCount, Math.Min(buffer.Length, bytes.Length - _position));
        bytes.AsSpan(_position, count).CopyTo(buffer);
        _position += count;

        return count;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        if (!canSeek)
        {
            throw new NotSupportedException();
        }

        _position = (int)offset + (origin == SeekOrigin.Begin ? 0 : origin == SeekOrigin.Current ? _position : bytes.Length);

        return _position;
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
