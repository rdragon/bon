using System.Numerics;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// How a message is read depends on the kind of stream, see <see cref="BonReader"/>. The result should always be the same.
/// Every stream contains some bytes, then two messages, and then some more bytes.
/// </summary>
public sealed class StreamTest : BonSerializerTestBase
{
    private static readonly byte[] Padding = [1, 2, 3];

    // The strings and arrays are both smaller and larger than the buffer of the reader.
    private static readonly string[] Strings = Enumerable.Range(0, 200).Select(i => new string('é', i * i / 4)).ToArray();
    private static readonly long[] Longs = Enumerable.Range(0, 5000).Select(i => i * 123456789012345L).ToArray();
    private static readonly byte[] Bytes = Enumerable.Range(0, 10_000).Select(i => (byte)i).ToArray();

    public static TheoryData<string> StreamKinds => ["MemoryStream", "HiddenBuffer", "PartOfBuffer", "Seekable", "NotSeekable"];

    [Theory, MemberData(nameof(StreamKinds))] public void ReadStrings(string kind) => Check(kind, Strings);
    [Theory, MemberData(nameof(StreamKinds))] public void ReadLongs(string kind) => Check(kind, Longs);
    [Theory, MemberData(nameof(StreamKinds))] public void ReadBytes(string kind) => Check(kind, Bytes);
    [Theory, MemberData(nameof(StreamKinds))] public void ReadDecimals(string kind) => Check(kind, Longs.Select(x => x / 7m).ToArray());
    [Theory, MemberData(nameof(StreamKinds))] public void ReadInt(string kind) => Check(kind, 12345);
    [Theory, MemberData(nameof(StreamKinds))] public void ReadClass(string kind) => Check(kind, new WithByteArray(Bytes), x => x.Values);

    [Theory, MemberData(nameof(StreamKinds))]
    public void ReadNumbers(string kind)
    {
        CheckNumbers<byte>(kind);
        CheckNumbers<sbyte>(kind);
        CheckNumbers<short>(kind);
        CheckNumbers<ushort>(kind);
        CheckNumbers<int>(kind);
        CheckNumbers<uint>(kind);
        CheckNumbers<long>(kind);
        CheckNumbers<ulong>(kind);
        CheckNumbers<float>(kind);
        CheckNumbers<double>(kind);
    }

    private void CheckNumbers<T>(string kind) where T : INumber<T>
    {
        var numbers = Longs.Select(T.CreateTruncating).ToArray();
        Check(kind, numbers);
        Check(kind, numbers.ToList());
        Check(kind, numbers.ToHashSet());
        Check(kind, System.Array.Empty<T>());
        Check(kind, new List<T>());
    }

    [Theory, MemberData(nameof(StreamKinds))]
    public void BonToJson(string kind)
    {
        var message = BonSerializer.Serialize(Longs);
        var stream = CreateStream(kind, message);

        Assert.Equal(BonSerializer.BonToJson(message), BonSerializer.BonToJson(stream).ToJsonString());
        Assert.Equal(BonSerializer.BonToJson(message), BonSerializer.BonToJson(stream).ToJsonString());
        CheckRest(stream);
    }

    [Theory, MemberData(nameof(StreamKinds))]
    public void Truncated(string kind)
    {
        var message = BonSerializer.Serialize(Strings);
        var stream = CreateStream(kind, message, Padding.Length + message.Length - 1);

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<string[]>(stream));
    }

    [Fact]
    public void PositionBehindTheEnd()
    {
        var stream = new MemoryStream(BonSerializer.Serialize(1)) { Position = 1000 };

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<int>(stream));
    }

    /// <summary>
    /// A stream can contain many small messages. Reading far beyond the end of each of them would be slow.
    /// </summary>
    [Fact]
    public void ReadsLittleMoreThanTheMessage()
    {
        var stream = new CountingStream([.. BonSerializer.Serialize("a"), .. new byte[100_000]]);

        Assert.Equal("a", BonSerializer.Deserialize<string>(stream));
        Assert.InRange(stream.ReadCount, 1, 256);
    }

    private void Check<T>(string kind, T value) => Check(kind, value, x => x);

    private void Check<T>(string kind, T value, Func<T, object?> getContents)
    {
        var stream = CreateStream(kind, BonSerializer.Serialize(value));

        Assert.Equal(getContents(value), getContents(BonSerializer.Deserialize<T>(stream)!));
        Assert.Equal(getContents(value), getContents(BonSerializer.Deserialize<T>(stream)!));
        CheckRest(stream);
    }

    private static void CheckRest(Stream stream)
    {
        var rest = new MemoryStream();
        stream.CopyTo(rest);
        Assert.Equal(Padding, rest.ToArray());
    }

    private static Stream CreateStream(string kind, byte[] message, int? length = null)
    {
        byte[] bytes = [.. Padding, .. message, .. message, .. Padding];
        bytes = bytes[..(length ?? bytes.Length)];

        Stream stream = kind switch
        {
            "MemoryStream" => new MemoryStream(bytes, 0, bytes.Length, writable: true, publiclyVisible: true),
            "HiddenBuffer" => new MemoryStream(bytes),
            "PartOfBuffer" => new MemoryStream([9, .. bytes, 9], 1, bytes.Length, writable: true, publiclyVisible: true),
            "Seekable" => new SlowStream(bytes, canSeek: true),
            "NotSeekable" => new SlowStream(bytes, canSeek: false),
        };

        stream.ReadExactly(new byte[Padding.Length]);
        return stream;
    }

    private sealed class CountingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public int ReadCount { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var result = base.Read(buffer, offset, count);
            ReadCount += result;
            return result;
        }
    }

    /// <summary>
    /// Returns fewer bytes than requested, like for example a network stream can do.
    /// </summary>
    private sealed class SlowStream(byte[] bytes, bool canSeek) : MemoryStream(bytes)
    {
        public override bool CanSeek => canSeek;
        public override long Length => canSeek ? base.Length : throw new NotSupportedException();
        public override long Position
        {
            get => canSeek ? base.Position : throw new NotSupportedException();
            set => base.Position = canSeek ? value : throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, 1000));
    }
}
