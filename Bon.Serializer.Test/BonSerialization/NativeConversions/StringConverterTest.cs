using System.Globalization;

namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

public sealed class StringConverterTest : BonSerializerTestBase
{
    [Theory]
    [InlineData("", null)]
    [InlineData("-9223372036854775810", long.MinValue)]
    [InlineData("-9223372036854775809", long.MinValue)]
    [InlineData("-9223372036854775808", long.MinValue)]
    [InlineData("1", 1L)]
    [InlineData("+1", 1L)]
    [InlineData(" \r\n\t1\r\n\t ", 1L)]
    [InlineData("1L", null)]
    [InlineData("1.0", 1L)]
    [InlineData("3.7", 3L)]
    [InlineData("-3.7", -3L)]
    [InlineData("1E3", 1000L)]
    [InlineData("1E+20", long.MaxValue)]
    [InlineData("1E+300", long.MaxValue)]
    [InlineData("9007199254740993.5", 9007199254740993L)]
    [InlineData("Infinity", long.MaxValue)]
    [InlineData("NaN", null)]
    [InlineData("1,0", null)]
    [InlineData("0x1", null)]
    [InlineData("1,000", null)]
    [InlineData("1_000", null)]
    [InlineData("1000", 1000L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    [InlineData("9223372036854775808", long.MaxValue)]
    [InlineData("9223372036854775809", long.MaxValue)]
    public void StringToNullableLong(string input, long? expected) => DeserializeSlow(input, expected);

    [Theory]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.NegativeInfinity, "-Infinity")]
    [InlineData(double.MinValue, "-1.7976931348623157E+308")]
    [InlineData(0.0, "0")]
    [InlineData(1.5, "1.5")]
    [InlineData(double.MaxValue, "1.7976931348623157E+308")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    public void DoubleToString(double input, string expected) => DeserializeSlow(input, expected);

    [Theory]
    [InlineData("", null)]
    [InlineData("NaN", double.NaN)]
    [InlineData("-Infinity", double.NegativeInfinity)]
    [InlineData("-1.7976931348623157E+308", double.MinValue)]
    [InlineData("0", 0.0)]
    [InlineData("1.5", 1.5)]
    [InlineData("+1.5", 1.5)]
    [InlineData(" \r\n\t1.5\r\n\t ", 1.5)]
    [InlineData("1,5", null)]
    [InlineData("1,000", null)]
    [InlineData("1,000.5", null)]
    [InlineData("1.7976931348623157E+308", double.MaxValue)]
    [InlineData("Infinity", double.PositiveInfinity)]
    public void StringToNullableDouble(string input, double? expected) => DeserializeSlow(input, expected);

    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public void LongRoundTrip(long value) => RoundTrip(value, x => x.ToString(Culture));

    [Fact] public void ULongRoundTrip() => RoundTrip(ulong.MaxValue, x => x.ToString(Culture));

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.MinValue)]
    [InlineData(float.MaxValue)]
    [InlineData(float.PositiveInfinity)]
    public void FloatRoundTrip(float value) => RoundTrip(value, x => x.ToString(Culture));

    [Theory]
    [InlineData(3.7f, "3.7")]
    [InlineData(0f, "0")]
    [InlineData(null, null)]
    public void NullableFloatToString(float? input, string? expected)
    {
        DeserializeSlow(input, expected);

        if (input is { } value)
        {
            DeserializeSlow(value, expected);
        }
    }

    [Theory]
    [InlineData(3.7, "3.7")]
    [InlineData(null, null)]
    public void NullableDoubleToString(double? input, string? expected) => DeserializeSlow(input, expected);

    [Fact]
    public void StringToFloatRoundsOnce()
    {
        DeserializeSlow("1.00000005960464477540", 1.0000001f);
        DeserializeSlow("1.00000005960464477540", (float?)1.0000001f);
    }

    [Theory]
    [InlineData("1.5", 1.5f)]
    [InlineData("1.5e3", 1500f)]
    [InlineData("1,5", null)]
    [InlineData("1,000", null)]
    [InlineData("1,000.5", null)]
    public void StringToFloat(string input, float? expected)
    {
        DeserializeSlow(input, expected);
        DeserializeSlow(input, expected ?? 0);
    }

    [Theory]
    [InlineData("1.5", true)]
    [InlineData("1,5", null)]
    public void StringToBool(string input, bool? expected)
    {
        DeserializeSlow(input, expected);
        DeserializeSlow(input, expected ?? false);
    }

    [Theory]
    [InlineData("1E+20", "100000000000000000000")]
    [InlineData("1E-05", "0.00001")]
    [InlineData("1.5e3", "1500")]
    [InlineData("1000.5", "1000.5")]
    [InlineData("1,5", null)]
    [InlineData("1,000", null)]
    [InlineData("1,000.5", null)]
    [InlineData("5-", null)]
    [InlineData(" -1.5 ", "-1.5")]
    [InlineData("1E+30", "79228162514264337593543950335")]
    [InlineData("NaN", null)]
    [InlineData("", null)]
    public void StringToDecimal(string input, string? expected)
    {
        decimal? expectedNumber = expected is null ? null : decimal.Parse(expected, Culture);
        DeserializeSlow(input, expectedNumber);
        DeserializeSlow(input, expectedNumber ?? 0);
    }

    [Theory]
    [InlineData("255", 255)]
    [InlineData("300", 255)]
    [InlineData("3.7", 3)]
    [InlineData("-1", 0)]
    public void StringToByte(string input, byte expected) => DeserializeSlow(input, expected);

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.MinValue)]
    [InlineData(double.MaxValue)]
    [InlineData(double.PositiveInfinity)]
    public void DoubleRoundTrip(double value) => RoundTrip(value, x => x.ToString(Culture));

    [Theory]
    [MemberData(nameof(DecimalRoundTripData))]
    public void DecimalRoundTrip(decimal value) => RoundTrip(value, x => x.ToString(Culture));

    public static TheoryData<decimal> DecimalRoundTripData => new() {
        { decimal.MinValue },
        { decimal.MaxValue },
    };

    [Theory]
    [MemberData(nameof(NullableDecimalRoundTripData))]
    public void NullableDecimalRoundTrip(decimal? value) => RoundTrip(value, x => x?.ToString(Culture));

    public static TheoryData<decimal?> NullableDecimalRoundTripData => new() {
        { decimal.MinValue },
        { null },
    };

    private void RoundTrip<T>(T value, Func<T, string?>? toString = null)
    {
        toString ??= (T x) => x?.ToString();
        DeserializeSlow(value, toString(value));
        DeserializeSlow(toString(value), value);
    }

    private static CultureInfo Culture => CultureInfo.InvariantCulture;
}
