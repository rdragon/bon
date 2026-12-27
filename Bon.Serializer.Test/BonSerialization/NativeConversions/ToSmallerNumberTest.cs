namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

public sealed class ToSmallerNumberTest : BonSerializerTestBase
{
    [Theory]
    [InlineData(byte.MinValue - 2, byte.MinValue)]
    [InlineData(byte.MinValue - 1, byte.MinValue)]
    [InlineData(byte.MinValue, byte.MinValue)]
    [InlineData(byte.MinValue + 1, 1)]
    [InlineData(byte.MaxValue, byte.MaxValue)]
    [InlineData(byte.MaxValue + 1, byte.MaxValue)]
    [InlineData(byte.MaxValue + 2, byte.MaxValue)]
    public void IntToByte(int value, byte expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(sbyte.MinValue - 2, sbyte.MinValue)]
    [InlineData(sbyte.MinValue - 1, sbyte.MinValue)]
    [InlineData(sbyte.MinValue, sbyte.MinValue)]
    [InlineData(sbyte.MaxValue, sbyte.MaxValue)]
    [InlineData(sbyte.MaxValue + 1, sbyte.MaxValue)]
    [InlineData(sbyte.MaxValue + 2, sbyte.MaxValue)]
    public void IntToSByte(int value, sbyte expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(short.MinValue - 2, short.MinValue)]
    [InlineData(short.MinValue - 1, short.MinValue)]
    [InlineData(short.MinValue, short.MinValue)]
    [InlineData(short.MaxValue, short.MaxValue)]
    [InlineData(short.MaxValue + 1, short.MaxValue)]
    [InlineData(short.MaxValue + 2, short.MaxValue)]
    public void IntToShort(int value, short expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(ushort.MinValue - 2, ushort.MinValue)]
    [InlineData(ushort.MinValue - 1, ushort.MinValue)]
    [InlineData(ushort.MinValue, ushort.MinValue)]
    [InlineData(ushort.MinValue + 1, 1)]
    [InlineData(ushort.MaxValue, ushort.MaxValue)]
    [InlineData(ushort.MaxValue + 1, ushort.MaxValue)]
    [InlineData(ushort.MaxValue + 2, ushort.MaxValue)]
    public void IntToUShort(int value, ushort expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(int.MinValue - 2L, int.MinValue)]
    [InlineData(int.MinValue - 1L, int.MinValue)]
    [InlineData(int.MinValue, int.MinValue)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(int.MaxValue + 1L, int.MaxValue)]
    [InlineData(int.MaxValue + 2L, int.MaxValue)]
    public void LongToInt(long value, int expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(uint.MinValue - 2L, uint.MinValue)]
    [InlineData(uint.MinValue - 1L, uint.MinValue)]
    [InlineData(uint.MinValue, uint.MinValue)]
    [InlineData(uint.MinValue + 1L, 1)]
    [InlineData(uint.MaxValue, uint.MaxValue)]
    [InlineData(uint.MaxValue + 1L, uint.MaxValue)]
    [InlineData(uint.MaxValue + 2L, uint.MaxValue)]
    public void LongToUInt(long value, uint expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(long.MaxValue, long.MaxValue)]
    [InlineData(long.MaxValue + 1UL, long.MaxValue)]
    [InlineData(long.MaxValue + 2UL, long.MaxValue)]
    public void ULongToLong(ulong value, long expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [InlineData(double.NaN, float.NaN)]
    [InlineData(double.NegativeInfinity, float.NegativeInfinity)]
    [InlineData(double.MinValue, float.NegativeInfinity)]
    [InlineData(-3.4028234663852886E+38, float.MinValue)]
    [InlineData(0, 0)]
    [InlineData(3.4028234663852886E+38, float.MaxValue)]
    [InlineData(double.MaxValue, float.PositiveInfinity)]
    [InlineData(double.PositiveInfinity, float.PositiveInfinity)]
    public void DoubleToFloat(double value, float expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    [Theory]
    [MemberData((nameof(DoubleToDecimalData)))]
    public void DoubleToDecimal(double value, decimal expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    public static TheoryData<double, decimal> DoubleToDecimalData => new() {
        { double.NaN, 0 },
        { double.NegativeInfinity, decimal.MinValue },
        { double.MinValue, decimal.MinValue },
        { -9999999999999.0, -9999999999999m },
        { 1.5, 1.5m },
        { 9999999999999.0, 9999999999999m },
        { double.MaxValue, decimal.MaxValue },
        { double.PositiveInfinity, decimal.MaxValue },
    };

    [Theory]
    [MemberData((nameof(DecimalToLongData)))]
    public void DecimalToLong(decimal value, long expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    public static TheoryData<decimal, long> DecimalToLongData => new() {
        { decimal.MinValue, long.MinValue },
        { -9999999999999, -9999999999999 },
        { 1.5m, 1 },
        { 9999999999999, 9999999999999 },
        { decimal.MaxValue, long.MaxValue },
    };

    [Theory]
    [MemberData((nameof(DecimalToLongData)))]
    public void NullableDecimalToNullableLong(decimal value, long expected) => DeserializeSlow((decimal?)value, (long?)expected, ForbidSchemaTypeOptimization);

    [Theory]
    [MemberData((nameof(DecimalToULongData)))]
    public void DecimalToULong(decimal value, ulong expected) => DeserializeSlow(value, expected, ForbidSchemaTypeOptimization);

    public static TheoryData<decimal, ulong> DecimalToULongData => new() {
        { decimal.MinValue, ulong.MinValue },
        { -9999999999999, ulong.MinValue },
        { 1.5m, 1 },
        { 9999999999999, 9999999999999 },
        { decimal.MaxValue, ulong.MaxValue },
    };

    [Theory]
    [InlineData(300.0, byte.MaxValue)]
    [InlineData(-1.0, byte.MinValue)]
    [InlineData(3.9, 3)]
    [InlineData(double.PositiveInfinity, byte.MaxValue)]
    public void DoubleToByte(double value, byte expected)
    {
        DeserializeSlow(value, expected);
        DeserializeSlow(value, (byte?)expected);
        DeserializeSlow((float)value, expected);
        DeserializeSlow((float?)value, expected);
    }

    /// <summary>
    /// These types cannot represent NaN, so the result is the default value, just like for a string that cannot be parsed.
    /// </summary>
    [Fact]
    public void NaNBecomesDefault()
    {
        Check<byte>();
        Check<int>();
        Check<long>();
        Check<ulong>();
        Check<decimal>();
        Check<char>();
        Check<DayOfWeek>();
        Check<DateTime>();
        Check<TimeSpan>();
        Check<DateOnly>();
        Check<DateTimeOffset>();

        void Check<T>() where T : struct
        {
            DeserializeSlow(double.NaN, default(T));
            DeserializeSlow(double.NaN, (T?)null);
            DeserializeSlow(float.NaN, default(T));
            DeserializeSlow(float.NaN, (T?)null);
            DeserializeSlow((float?)float.NaN, default(T));
            DeserializeSlow((double?)double.NaN, (T?)null);
        }
    }

    /// <summary>
    /// These types can represent NaN, so it is kept.
    /// </summary>
    [Fact]
    public void NaNIsKeptByFloatingPointTypes()
    {
        DeserializeSlow(double.NaN, (float?)float.NaN);
        DeserializeSlow(float.NaN, (double?)double.NaN);
        DeserializeSlow((double?)double.NaN, float.NaN);
        DeserializeSlow((float?)float.NaN, double.NaN);
    }

    [Fact]
    public void DecimalToSmallIntegers()
    {
        DeserializeSlow(300m, byte.MaxValue);
        DeserializeSlow(-1m, uint.MinValue);
        DeserializeSlow(-3.9m, -3);
    }

    /// <summary>
    /// All nullable integers of the same signedness share a schema, so here the readers of the nullable types see values that are too large.
    /// </summary>
    [Fact]
    public void NullableToSmallerNullable()
    {
        DeserializeSlow((int?)300, (sbyte?)sbyte.MaxValue);
        DeserializeSlow((long?)long.MinValue, (short?)short.MinValue);
        DeserializeSlow((long?)long.MaxValue, (int?)int.MaxValue);
        DeserializeSlow((uint?)300, (byte?)byte.MaxValue);
        DeserializeSlow((ulong?)ulong.MaxValue, (ushort?)ushort.MaxValue);
        DeserializeSlow((ulong?)ulong.MaxValue, (uint?)uint.MaxValue);
        DeserializeSlow((ulong?)ulong.MaxValue, (char?)char.MaxValue);
        DeserializeSlow((ulong?)ulong.MaxValue, char.MaxValue);
        DeserializeSlow((long?)long.MaxValue, (DateOnly?)null);
    }

    /// <summary>
    /// The source generated code calls these readers directly if the schema of a member did not change.
    /// </summary>
    [Fact]
    public void NullableReadersOfGeneratedCode()
    {
        Check(300, NativeSerializer.ReadNullableSByte, sbyte.MaxValue);
        Check(-300, NativeSerializer.ReadNullableSByte, sbyte.MinValue);
        Check(long.MinValue, NativeSerializer.ReadNullableShort, short.MinValue);
        Check(long.MaxValue, NativeSerializer.ReadNullableInt, int.MaxValue);
        CheckUnsigned(300, NativeSerializer.ReadNullableByte, byte.MaxValue);
        CheckUnsigned(ulong.MaxValue, NativeSerializer.ReadNullableUShort, ushort.MaxValue);
        CheckUnsigned(ulong.MaxValue, NativeSerializer.ReadNullableUInt, uint.MaxValue);
        CheckUnsigned(ulong.MaxValue, NativeSerializer.ReadNullableChar, char.MaxValue);
        CheckUnsigned(ulong.MaxValue, NativeSerializer.ReadNullableDateOnly, null);

        static void Check<T>(long value, Func<BinaryReader, T?> read, T? expected) where T : struct =>
            CheckBytes(writer => WholeNumberSerializer.WriteSigned(writer, value), read, expected);

        static void CheckUnsigned<T>(ulong value, Func<BinaryReader, T?> read, T? expected) where T : struct =>
            CheckBytes(writer => WholeNumberSerializer.Write(writer, value), read, expected);

        static void CheckBytes<T>(Action<BinaryWriter> write, Func<BinaryReader, T?> read, T? expected) where T : struct
        {
            var stream = new MemoryStream();
            write(new BinaryWriter(stream));
            stream.Position = 0;
            Assert.Equal(expected, read(new BinaryReader(stream)));
        }
    }
}
