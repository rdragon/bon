using System.Runtime.CompilerServices;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Every thread reuses the <see cref="BonWriter"/> and <see cref="BonReader"/> of the previous message.
/// </summary>
public sealed class ReuseTest : BonSerializerTestBase
{
    [Fact]
    public void WriteMessageWhileWritingMessage()
    {
        var inner = BonSerializer.Serialize("inner");
        var expected = BonSerializer.Serialize(new WithCallback { Before = 1, Bytes = inner, After = 2 });
        var value = new WithCallback { Before = 1, GetBytes = () => BonSerializer.Serialize("inner"), After = 2 };

        Assert.Equal(expected, BonSerializer.Serialize(value));
        Assert.Equal(expected, BonSerializer.Serialize(value));
    }

    [Fact]
    public void ReadMessageWhileReadingMessage()
    {
        var inner = BonSerializer.Serialize("inner");
        var message = BonSerializer.Serialize(new WithCallback { Before = 1, Bytes = inner, After = 2 });
        string? result = null;
        WithCallback.BytesSet.Value = bytes => result = BonSerializer.Deserialize<string>(bytes);
        var value = BonSerializer.Deserialize<WithCallback>(message)!;
        WithCallback.BytesSet.Value = null;

        Assert.Equal("inner", result);
        Assert.Equal((1, 2), (value.Before, value.After));
    }

    [Fact]
    public void WriteAfterException()
    {
        var expected = BonSerializer.Serialize(WithInt70);
        var value = new WithCallback { Before = 1, GetBytes = () => throw new NotSupportedException() };

        Assert.Throws<NotSupportedException>(() => BonSerializer.Serialize(value));
        Assert.Equal(expected, BonSerializer.Serialize(WithInt70));

        var stream = new MemoryStream();
        Assert.Throws<NotSupportedException>(() => BonSerializer.Serialize(stream, value));
        Assert.Equal(expected, BonSerializer.Serialize(WithInt70));
    }

    [Fact]
    public void ReadAfterException()
    {
        var message = BonSerializer.Serialize(WithInt70);

        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<WithInt>(message[..^1]));
        Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<WithInt>([.. message, 0]));
        Assert.Equal(WithInt70, BonSerializer.Deserialize<WithInt>(message));
        Assert.Equal(WithInt70, BonSerializer.Deserialize<WithInt>(new MemoryStream(message)));
    }

    /// <summary>
    /// The writer has a large buffer after the first message, or none.
    /// </summary>
    [Theory]
    [InlineData(100)]
    [InlineData(10_000)]
    [InlineData(50_000)]
    [InlineData(1_000_000)]
    public void WriteAfterLargeMessage(int length)
    {
        var expected = BonSerializer.Serialize(WithInt70);
        var bytes = Enumerable.Range(0, length).Select(i => (byte)i).ToArray();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(bytes, BonSerializer.Deserialize<byte[]>(BonSerializer.Serialize(bytes)));
            Assert.Equal(expected, BonSerializer.Serialize(WithInt70));
        }
    }

    /// <summary>
    /// The thread keeps the writer, but it should not keep the stream.
    /// </summary>
    [Theory]
    [InlineData(100)]
    [InlineData(1_000_000)] // The buffer is too large to keep.
    public void StreamIsReleased(int length)
    {
        var stream = SerializeToNewStream(new string('a', length));
        GC.Collect();

        Assert.False(stream.IsAlive);
    }

    // This is a separate method, because otherwise a local variable could keep the stream alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference SerializeToNewStream(string value)
    {
        var stream = new MemoryStream();
        BonSerializer.Serialize(stream, value);

        return new WeakReference(stream);
    }

    /// <summary>
    /// Only a message with the schema that the type currently has can be read without reading the schema.
    /// </summary>
    [Fact]
    public void ReadSameTypeFromDifferentSchemas()
    {
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal([1, 2], BonSerializer.Deserialize<int[]>(BonSerializer.Serialize(new[] { 1, 2 }))!);
            Assert.Equal([1, 2], BonSerializer.Deserialize<int[]>(BonSerializer.Serialize(new[] { 1L, 2L }))!);
            Assert.Equal([1, 2], BonSerializer.Deserialize<int[]>(BonSerializer.Serialize(new[] { "1", "2" }))!);
            Assert.Equal([1, 2], BonSerializer.Deserialize<int[]>(BonSerializer.Serialize(new List<int?> { 1, 2 }))!);
        }
    }

    [Fact]
    public void UseMultipleThreads()
    {
        Parallel.For(0, 1000, i =>
        {
            var numbers = Enumerable.Range(i, i % 100).ToArray();
            Assert.Equal(numbers, BonSerializer.Deserialize<int[]>(BonSerializer.Serialize(numbers)));
            Assert.Equal(new WithInt(i), BonSerializer.Deserialize<WithInt>(BonSerializer.Serialize(new WithInt(i))));
        });
    }
}

[BonObject]
public sealed class WithCallback
{
    private byte[] _bytes = [];

    public static ThreadLocal<Action<byte[]>?> BytesSet { get; } = new();

    public Func<byte[]>? GetBytes { get; init; }

    [BonMember(1)] public int Before { get; set; }

    [BonMember(2)]
    public byte[] Bytes
    {
        get => GetBytes?.Invoke() ?? _bytes;
        set
        {
            _bytes = value;
            BytesSet.Value?.Invoke(value);
        }
    }

    [BonMember(3)] public int After { get; set; }
}
