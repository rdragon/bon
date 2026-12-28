namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// If a type has multiple members in a row that always take up the same number of bytes, then these are read and written all at once.
/// Structs are directly written to the array or list that contains them.
/// </summary>
public sealed class FixedWidthTest : BonSerializerTestBase
{
    private static WithFixedWidths CreateValue(int i) => new(
        i % 2 == 0, (byte)i, (sbyte)-i, (short)(-300 * i), (ushort)(600 * i), -70_000 * i, 3_000_000_000 + (uint)i, i % 3 == 0 ? null : "text" + i,
        -5_000_000_000 * i, i % 5 == 0 ? null : i, ulong.MaxValue - (ulong)i, i / 7f, i / 7.0, (SmallEnum)(i % 3), new DateTime(2020, 1, 1).AddMinutes(i),
        new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(i), TimeSpan.FromSeconds(-i), new TimeOnly(i), (i, -i));

    private static readonly WithFixedWidths[] Values = Enumerable.Range(0, 100).Select(CreateValue).ToArray();

    [Fact] public void Single() => RoundTripFast(Values[4]);
    [Fact] public void ArrayRoundTrip() => RoundTripSlow(Values);
    [Fact] public void EmptyArray() => RoundTripSlow(System.Array.Empty<WithFixedWidths>());
    [Fact] public void NullArray() => RoundTripSlow<WithFixedWidths[]?>(null);
    [Fact] public void ListRoundTrip() => RoundTripSlow(Values.ToList());
    [Fact] public void NullList() => RoundTripSlow<List<WithFixedWidths>?>(null);
    [Fact] public void ReadOnlyListRoundTrip() => RoundTripSlow<IReadOnlyList<WithFixedWidths>>(Values);
    [Fact] public void HashSetRoundTrip() => RoundTripSlow(Values.ToHashSet());
    [Fact] public void Nullables() => RoundTripSlow(new WithFixedWidths?[] { Values[1], null, Values[2] });
    [Fact] public void EmptyStructs() => RoundTripSlow(new EmptyStruct[3]);

    /// <summary>
    /// The buffer of the writer is smaller than the message, so it is written to the stream in parts.
    /// </summary>
    [Fact]
    public void WriteToStream()
    {
        using var stream = new MemoryStream();
        BonSerializer.Serialize(stream, Values);

        Assert.Equal(BonSerializer.Serialize(Values), stream.ToArray());
        Assert.True(stream.Length > 8192);
    }

    [Fact]
    public void Members()
    {
        var value = new WithFixedWidthCollections
        {
            Array = Values,
            List = [.. Values],
            Set = [.. Values],
            ReadOnlyList = Values,
            Nullables = [Values[1], null, Values[2]],
        };

        var actual = BonSerializer.Deserialize<WithFixedWidthCollections>(BonSerializer.Serialize(value))!;

        Assert.Equal(value.Array, actual.Array);
        Assert.Equal(value.List, actual.List);
        Assert.Equal(value.Set, actual.Set);
        Assert.Equal(value.ReadOnlyList, actual.ReadOnlyList);
        Assert.Equal(value.Nullables, actual.Nullables);
    }

    [Fact]
    public void OnDeserializedIsCalledForEachElement()
    {
        var bytes = BonSerializer.Serialize(new StructWithOnDeserialized[] { new() { Int1 = 1 }, new() { Int1 = 2 } });

        var actual = BonSerializer.Deserialize<StructWithOnDeserialized[]>(bytes)!;

        Assert.Equal([(1, 1), (2, 1)], actual.Select(x => (x.Int1, x.OnDeserializedCalls)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Streams(bool canSeek)
    {
        Check(Values);
        Check(Enumerable.Range(0, 100).Select(i => new WithManyLongs { X1 = i, X32 = -i, X33 = i * i, X40 = long.MaxValue - i }).ToArray());

        void Check<T>(T[] values)
        {
            byte[] message = BonSerializer.Serialize(values);
            using var stream = new TestStream([.. message, .. message], canSeek);

            Assert.Equal(values, BonSerializer.Deserialize<T[]>(stream));
            Assert.Equal(values, BonSerializer.Deserialize<T[]>(stream));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Truncated(bool canSeek)
    {
        var message = BonSerializer.Serialize(Values[1]);

        for (var length = 0; length < message.Length; length++)
        {
            using var stream = new TestStream(message[..length], canSeek);
            Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<WithFixedWidths>(stream));
            Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<WithFixedWidths>(message[..length]));
        }
    }

    private sealed class TestStream(byte[] bytes, bool canSeek) : MemoryStream(bytes)
    {
        public override bool CanSeek => canSeek;
    }
}
