using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// The numbers in a collection are read and written all at once.
/// </summary>
public sealed class NumberCollectionTest : BonSerializerTestBase
{
    private static readonly int[] Ints = [.. Enumerable.Range(-5_000, 10_000)];
    private static readonly double[] Doubles = [0, -0.0, 1.5, double.NaN, double.PositiveInfinity, double.MinValue];

    private static readonly WithNumberLists Value = new()
    {
        Ints = [.. Ints],
        ReadOnlyInts = Ints,
        Bytes = [1, 2, 255],
        Doubles = [.. Doubles],
    };

    [Fact]
    public void RoundTrip()
    {
        var result = BonSerializer.Deserialize<WithNumberLists>(BonSerializer.Serialize(Value));

        Assert.NotNull(result);
        Assert.Equal(Value.Ints, result.Ints);
        Assert.Equal(Value.ReadOnlyInts, result.ReadOnlyInts);
        Assert.Equal(Value.Bytes, result.Bytes);
        Assert.Equal(Value.Doubles, result.Doubles);
    }

    [Fact]
    public void ReadFromStreamThatCannotSeek()
    {
        using var compressed = new MemoryStream();

        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            BonSerializer.Serialize(gzip, Value);
        }

        compressed.Position = 0;
        using var stream = new GZipStream(compressed, CompressionMode.Decompress);
        var result = BonSerializer.Deserialize<WithNumberLists>(stream);

        Assert.Equal(Value.Ints, result?.Ints);
        Assert.Equal(Value.Doubles, result?.Doubles);
    }

    [Fact]
    public void EmptyAndNull()
    {
        var result = BonSerializer.Deserialize<WithNumberLists>(BonSerializer.Serialize(new WithNumberLists { Ints = [] }));

        Assert.NotNull(result);
        Assert.Empty(result.Ints!);
        Assert.Null(result.Bytes);
    }

    [Fact]
    public void NullableNumbers()
    {
        // The first array takes up one byte per number, so fewer bytes than the array has in memory.
        RoundTripSlow<int?[]>([1, null, 0, -1]);
        RoundTripSlow<List<int?>>([1, null, int.MinValue, int.MaxValue]);
        RoundTripSlow<byte?[]>([0, null, 255]);
        RoundTripSlow<ulong?[]>([0, null, ulong.MaxValue]);
        RoundTripSlow<long?[]>([long.MinValue, null, long.MaxValue]);
        RoundTripSlow<float?[]>([0, null, 1.5f, float.NaN]);
        RoundTripSlow<double?[]>([0, null, -1.5, double.PositiveInfinity]);
    }

    /// <summary>
    /// A collection of nullable integers should be written in the same way as the separate numbers.
    /// </summary>
    [Fact]
    public void NullableIntegersOfAllSizes()
    {
        CheckNullableIntegers<byte>(NativeSerializer.WriteNullableByte);
        CheckNullableIntegers<sbyte>(NativeSerializer.WriteNullableSByte);
        CheckNullableIntegers<short>(NativeSerializer.WriteNullableShort);
        CheckNullableIntegers<ushort>(NativeSerializer.WriteNullableUShort);
        CheckNullableIntegers<int>(NativeSerializer.WriteNullableInt);
        CheckNullableIntegers<uint>(NativeSerializer.WriteNullableUInt);
        CheckNullableIntegers<long>(NativeSerializer.WriteNullableLong);
        CheckNullableIntegers<ulong>(NativeSerializer.WriteNullableULong);
    }

    private void CheckNullableIntegers<T>(Action<BonWriter, T?> writeNumber) where T : struct, IBinaryInteger<T>, IMinMaxValue<T>
    {
        // All numbers around a power of two, and null between them.
        var numbers = Enumerable.Range(0, 64)
            .Select(i => UInt128.One << i)
            .SelectMany(power => new[] { power - 2, power - 1, power, power + 1, UInt128.Zero - power, UInt128.Zero - power - 1 })
            .SelectMany(number => new T?[] { T.CreateTruncating(number), null })
            .Concat([T.MinValue, T.MaxValue, null, null])
            .ToArray();

        CheckNullableNumbers(numbers, writeNumber);

        // Numbers that do not fit in the other type should become the closest number that fits.
        CheckReading(numbers, numbers.Select(Saturate<byte>).ToArray());
        CheckReading(numbers, numbers.Select(Saturate<int>).ToArray());
        CheckReading(numbers, numbers.Select(Saturate<long>).ToArray());
        CheckReading(numbers, numbers.Select(Saturate<ulong>).ToArray());
        CheckReading(numbers, numbers.Select(Saturate<double>).ToArray());

        static TOut? Saturate<TOut>(T? number) where TOut : struct, INumber<TOut> => number is { } x ? TOut.CreateSaturating(x) : null;
    }

    [Fact]
    public void NullableFractionalNumbers()
    {
        CheckNullableNumbers<double>(
            [1.5, null, 0, -0.0, null, null, 0, 0, double.NaN, double.Epsilon, double.MinValue, double.PositiveInfinity, -1],
            NativeSerializer.WriteNullableDouble);

        CheckNullableNumbers<float>(
            [1.5f, null, 0, -0f, null, null, 0, 0, float.NaN, float.Epsilon, float.MinValue, float.PositiveInfinity, -1],
            NativeSerializer.WriteNullableFloat);
    }

    /// <summary>
    /// Checks collections of different sizes that contain the numbers over and over.
    /// </summary>
    private void CheckNullableNumbers<T>(T?[] numbers, Action<BonWriter, T?> writeNumber) where T : struct, INumber<T>, IMinMaxValue<T>
    {
        // The last one does not fit in the initial buffer.
        foreach (var count in new[] { 0, 1, 2, 255, 256, 257, 512, 513, numbers.Length, 20 * numbers.Length, 5_000 })
        {
            var values = Enumerable.Range(0, count).Select(i => numbers[i % numbers.Length]).ToArray();
            using var expectedWriter = new BonWriter();
            IntSerializer.Write(expectedWriter, count);
            System.Array.ForEach(values, value => writeNumber(expectedWriter, value));
            var expected = expectedWriter.ToArray();

            using var writer = new BonWriter();
            NativeSerializer.WriteNullableNumbers<T>(writer, values);
            Assert.Equal(expected, writer.ToArray());

            var stream = new MemoryStream();
            using var streamWriter = new BonWriter(stream);
            NativeSerializer.WriteNullableNumbers<T>(streamWriter, values.ToList());
            streamWriter.Flush();
            Assert.Equal(expected, stream.ToArray());

            CheckReading(values, values);
        }
    }

    private void CheckReading<TIn, TOut>(TIn?[] values, TOut?[] expected) where TIn : struct where TOut : struct
    {
        var bytes = BonSerializer.Serialize(values);
        Assert.Equal(expected, BonSerializer.Deserialize<TOut?[]>(bytes));
        Assert.Equal(expected, BonSerializer.Deserialize<List<TOut?>>(bytes));

        // Is read in blocks.
        using var buffered = new BufferedStream(new MemoryStream([.. bytes, 1, 2, 3]));
        Assert.Equal(expected, BonSerializer.Deserialize<TOut?[]>(buffered));
        Assert.Equal(bytes.Length, buffered.Position);

        using var compressed = new MemoryStream();

        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            gzip.Write(bytes);
        }

        compressed.Position = 0;
        using var notSeekable = new GZipStream(compressed, CompressionMode.Decompress);
        Assert.Equal(expected, BonSerializer.Deserialize<TOut?[]>(notSeekable));
    }

    /// <summary>
    /// The bytes after the message should not be used if the message is a part of a larger array.
    /// </summary>
    [Fact]
    public void NullableIntegersWithMissingBytes()
    {
        var bytes = BonSerializer.Serialize(Enumerable.Repeat<int?>(1_000_000, 100).ToArray());

        for (var count = bytes.Length - 20; count < bytes.Length; count++)
        {
            Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<int?[]>(bytes.AsMemory(0, count)));
        }
    }

    /// <summary>
    /// If another thread changes an element while it is being written, then it can look like null with a number that is not zero.
    /// It should still be written as a single byte, because otherwise the rest of the message cannot be read.
    /// </summary>
    [Fact]
    public void NullWithNumber()
    {
        Check<byte>(200);
        Check<int>(-1_000_000);
        Check<long>(long.MaxValue);
        Check<ulong>(ulong.MaxValue);
        Check<float>(1.5f);
        Check<double>(1.5);

        static void Check<T>(T number) where T : struct, INumber<T>, IMinMaxValue<T>
        {
            var values = new T?[] { number };
            Unsafe.As<T?, bool>(ref values[0]) = false; // A Nullable<T> starts with the field for HasValue.
            Assert.Equal(number, values[0].GetValueOrDefault());

            using var writer = new BonWriter();
            NativeSerializer.WriteNullableNumbers<T>(writer, values);
            Assert.Equal([1, 255], writer.ToArray());
        }
    }

    [Fact]
    public void NullableNumbersAsMembers()
    {
        var value = new WithNullableNumbers { Ints = [1, null, -1000], Longs = [null, long.MaxValue], Bytes = [255, null], Set = [5, null], Doubles = [0, null, -1.5], Floats = [null, 2.5f], ULongs = [ulong.MaxValue, null, 0], DoubleList = [null, double.NaN, -0.0] };
        var bytes = BonSerializer.Serialize(value);
        var result = BonSerializer.Deserialize<WithNullableNumbers>(bytes);

        Assert.Equal(value.Ints, result?.Ints);
        Assert.Equal(value.Longs, result?.Longs);
        Assert.Equal(value.Bytes, result?.Bytes);
        Assert.Equal(value.Set, result?.Set);
        Assert.Equal(value.Doubles, result?.Doubles);
        Assert.Equal(value.Floats, result?.Floats);
        Assert.Equal(value.ULongs, result?.ULongs);
        Assert.Equal(value.DoubleList, result?.DoubleList);
        Assert.Null(result?.Missing);
    }

    [Fact]
    public void NullableNumbersOfAnotherType()
    {
        DeserializeSlow<long?[], int?[]>([1, null, long.MaxValue, long.MinValue], [1, null, int.MaxValue, int.MinValue]);
        DeserializeSlow<int?[], byte?[]>([1, null, -1, 1000], [1, null, 0, 255]);
        DeserializeSlow<ulong?[], long?[]>([1, null, ulong.MaxValue], [1, null, long.MaxValue]);
        DeserializeSlow<double?[], int?[]>([1, null, 1e10], [1, null, int.MaxValue]);
        DeserializeSlow<int?[], double?[]>([1, null, -5], [1, null, -5]);
        DeserializeSlow<int[], int?[]>([1, 0, -5], [1, 0, -5]);
        DeserializeSlow<int?[], int[]>([1, null, -5], [1, 0, -5]);
    }
}

[BonObject]
public sealed class WithNullableNumbers
{
    [BonMember(1)] public int?[]? Ints { get; set; }
    [BonMember(2)] public List<long?>? Longs { get; set; }
    [BonMember(3)] public IEnumerable<byte?>? Bytes { get; set; }
    [BonMember(4)] public HashSet<int?>? Set { get; set; }
    [BonMember(5)] public int?[]? Missing { get; set; }
    [BonMember(6)] public double?[]? Doubles { get; set; }
    [BonMember(7)] public IReadOnlyList<float?>? Floats { get; set; }
    [BonMember(8)] public ulong?[]? ULongs { get; set; }
    [BonMember(9)] public IList<double?>? DoubleList { get; set; }
}

[BonObject]
public sealed class WithNumberLists
{
    [BonMember(1)] public List<int>? Ints { get; set; }
    [BonMember(2)] public IReadOnlyList<int>? ReadOnlyInts { get; set; }
    [BonMember(3)] public List<byte>? Bytes { get; set; }
    [BonMember(4)] public List<double>? Doubles { get; set; }
}
