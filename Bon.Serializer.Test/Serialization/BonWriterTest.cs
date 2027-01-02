namespace Bon.Serializer.Test.Serialization;

/// <summary>
/// The output of a <see cref="BonWriter"/> should be the same with and without a stream, and equal to the output of a <see cref="BinaryWriter"/>.
/// </summary>
public sealed class BonWriterTest : BonSerializerTestBase
{
    /// <summary>
    /// Every value is written at different positions, so that it sometimes does not fit in the rest of the buffer.
    /// </summary>
    [Fact]
    public void ValuesAtTheEndOfTheBuffer()
    {
        for (var offset = 4096 - 20; offset <= 4096 + 1; offset++)
        {
            Check(offset, writer => writer.Write((byte)200), writer => writer.Write((byte)200));
            Check(offset, writer => writer.Write((sbyte)-2), writer => writer.Write((sbyte)-2));
            Check(offset, writer => writer.Write(true), writer => writer.Write(true));
            Check(offset, writer => writer.Write((short)-12345), writer => writer.Write((short)-12345));
            Check(offset, writer => writer.Write((ushort)54321), writer => writer.Write((ushort)54321));
            Check(offset, writer => writer.Write(-123456789), writer => writer.Write(-123456789));
            Check(offset, writer => writer.Write(3123456789), writer => writer.Write(3123456789));
            Check(offset, writer => writer.Write(-1234567890123456789), writer => writer.Write(-1234567890123456789));
            Check(offset, writer => writer.Write(ulong.MaxValue - 5), writer => writer.Write(ulong.MaxValue - 5));
            Check(offset, writer => writer.Write(1.5f), writer => writer.Write(1.5f));
            Check(offset, writer => writer.Write(-1.1), writer => writer.Write(-1.1));
            Check(offset, writer => writer.Write(-123456789012345678901.2345m), writer => writer.Write(-123456789012345678901.2345m));
            Check(offset, writer => writer.Write("abcé"), writer => writer.Write("abcé"));

            // Variable-width integers of two, three, five and nine bytes.
            Check(offset, writer => WholeNumberSerializer.Write(writer, 0x0123456789ABCDEF), writer => writer.Write([0xF0, 0xEF, 0xCD, 0xAB, 0x89, 0x67, 0x45, 0x23, 0x01]));
            Check(offset, writer => WholeNumberSerializer.Write(writer, 0x03E8), writer => writer.Write([0x83, 0xE8]));
            Check(offset, writer => WholeNumberSerializer.Write(writer, 0x0186A0), writer => writer.Write([0xC1, 0xA0, 0x86]));
            Check(offset, writer => WholeNumberSerializer.Write(writer, 0x0212345678), writer => writer.Write([0xE2, 0x78, 0x56, 0x34, 0x12]));
        }
    }

    [Theory]
    [InlineData("a")]
    [InlineData("é")]
    [InlineData("€")]
    [InlineData("😀")]
    [InlineData("\ud83d")] // Half of a character. Is written as a replacement character.
    public void Strings(string part)
    {
        foreach (var count in Enumerable.Range(0, 150).Concat([1365, 1366, 4095, 4096, 4097, 5461, 5462, 20_000]))
        {
            var text = string.Concat(Enumerable.Repeat(part, count));
            Check(100, writer => writer.Write(text), writer => writer.Write(text));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(1023)]
    [InlineData(1024)]
    [InlineData(1025)]
    [InlineData(100_000)]
    public void Numbers(int count)
    {
        var numbers = Enumerable.Range(0, count).Select(i => i * 1234567).ToArray();

        Check(100, writer => writer.WriteNumbers<int>(numbers), writer => System.Array.ForEach(numbers, writer.Write));
    }

    [Fact]
    public void CollectionsOfNumbers()
    {
        int[] numbers = [1, -2, 3];
        var expected = BonSerializer.Serialize(numbers);

        Assert.Equal(expected, BonSerializer.Serialize(numbers.ToList()));
        Assert.Equal(expected, BonSerializer.Serialize<IList<int>>([.. numbers]));
        Assert.Equal(expected, BonSerializer.Serialize<IReadOnlyList<int>>(numbers));
        Assert.Equal(expected, BonSerializer.Serialize<ICollection<int>>(new LinkedList<int>(numbers)));
        Assert.Equal(expected, BonSerializer.Serialize(numbers.Select(x => x)));
        Assert.Equal(expected, BonSerializer.Serialize(new List<int>(100) { 1, -2, 3 }));
    }

    [Fact]
    public void ExceptionWhileWriting()
    {
        var stream = new MemoryStream();
        IEnumerable<string>[] value = [["a"], FailingEnumerable()];

        Assert.Throws<NotImplementedException>(() => BonSerializer.Serialize(stream, value));
        Assert.Throws<NotImplementedException>(() => BonSerializer.Serialize(value));

        // The buffer is reused, but its contents are not.
        stream.SetLength(0);
        BonSerializer.Serialize(stream, "b");
        Assert.Equal(BonSerializer.Serialize("b"), stream.ToArray());
        Assert.Equal("b", BonSerializer.Deserialize<string>(stream.ToArray()));
    }

    private static IEnumerable<string> FailingEnumerable()
    {
        yield return "a";
        throw new NotImplementedException();
    }

    /// <summary>
    /// Writes a number of bytes, then the value and then another byte.
    /// </summary>
    private static void Check(int offset, Action<BonWriter> write, Action<BinaryWriter> writeExpected)
    {
        var expected = new MemoryStream();
        var binaryWriter = new BinaryWriter(expected);
        binaryWriter.Write(new byte[offset]);
        writeExpected(binaryWriter);
        binaryWriter.Write((byte)1);

        using var withoutStream = new BonWriter();
        WriteAll(withoutStream);
        Assert.Equal(expected.ToArray(), withoutStream.ToArray());

        var actual = new MemoryStream();
        using var withStream = new BonWriter(actual);
        WriteAll(withStream);
        withStream.Flush();
        Assert.Equal(expected.ToArray(), actual.ToArray());

        void WriteAll(BonWriter writer)
        {
            for (var i = 0; i < offset; i++)
            {
                writer.Write((byte)0);
            }

            write(writer);
            writer.Write((byte)1);
        }
    }
}
