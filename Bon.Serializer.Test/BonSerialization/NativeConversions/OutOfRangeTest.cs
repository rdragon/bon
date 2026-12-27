namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

/// <summary>
/// Not every number is a valid date or time. Converting a number that is not should not throw, but result in the default value.
/// </summary>
public sealed class OutOfRangeTest : BonSerializerTestBase
{
    [Theory]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public void LongToDatesAndTimes(long value)
    {
        DeserializeSlow(value, default(DateTime));
        DeserializeSlow(value, default(DateTimeOffset));
        DeserializeSlow(value, default(TimeOnly));
        DeserializeSlow(value, (DateTime?)null);
        DeserializeSlow(value, (DateTimeOffset?)null);
        DeserializeSlow(value, (TimeOnly?)null);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public void LongToDateOnly(long value)
    {
        DeserializeSlow(value, default(DateOnly));
        DeserializeSlow(value, (DateOnly?)null);
    }

    [Fact]
    public void LimitsAreValid()
    {
        DeserializeSlow(0L, DateTime.MinValue);
        DeserializeSlow(DateTime.MaxValue.Ticks, DateTime.MaxValue);
        DeserializeSlow(DateTime.MaxValue.Ticks, DateTimeOffset.MaxValue);
        DeserializeSlow(TimeOnly.MaxValue.Ticks, TimeOnly.MaxValue);
        DeserializeSlow(DateOnly.MaxValue.DayNumber, DateOnly.MaxValue);
        DeserializeSlow(long.MinValue, TimeSpan.MinValue);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1 << 20)]
    [InlineData(-256)]
    public void MultipleOf256ToBool(int value)
    {
        DeserializeSlow(value, true);
        DeserializeSlow(value, (bool?)true);
        DeserializeSlow(value.ToString(), true);
    }

    [Theory]
    [InlineData(-1e20, true)]
    [InlineData(-300, true)]
    [InlineData(-1, true)]
    [InlineData(-0.9, true)]
    [InlineData(0, false)]
    [InlineData(0.9, true)]
    [InlineData(256, true)]
    [InlineData(1e20, true)]
    public void DecimalAndDoubleToBool(double value, bool expected)
    {
        DeserializeSlow((decimal)value, expected);
        DeserializeSlow((decimal)value, (bool?)expected);
        DeserializeSlow(value, expected);
        DeserializeSlow(value, (bool?)expected);
    }

    [Fact]
    public void NullDecimalToBool()
    {
        DeserializeSlow((decimal?)null, false);
        DeserializeSlow((decimal?)null, (bool?)null);
    }
}
