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
    [InlineData(int.MaxValue)]
    public void IntToDateOnly(int value)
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
}
