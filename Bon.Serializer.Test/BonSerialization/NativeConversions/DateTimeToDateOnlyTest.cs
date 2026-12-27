using System.Globalization;

namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

/// <summary>
/// A DateTime is stored as a number of ticks and a DateOnly as a number of days. The date should be kept anyway.
/// </summary>
public sealed class DateTimeToDateOnlyTest : BonSerializerTestBase
{
    public static TheoryData<DateTime, DateOnly> Dates => new()
    {
        { DateTime.MinValue, DateOnly.MinValue },
        { new(1, 1, 1, 0, 0, 1, DateTimeKind.Utc), DateOnly.MinValue },
        { new(1, 1, 2, 0, 0, 0, DateTimeKind.Utc), new(1, 1, 2) },
        { new(2024, 2, 29, 0, 0, 0, DateTimeKind.Utc), new(2024, 2, 29) },
        { new(2024, 2, 29, 23, 59, 59, DateTimeKind.Utc), new(2024, 2, 29) },
        { DateTime.MaxValue, DateOnly.MaxValue },
    };

    [Theory]
    [MemberData(nameof(Dates))]
    public void KeepsDate(DateTime dateTime, DateOnly date)
    {
        DeserializeSlow(dateTime, date);
        DeserializeSlow(dateTime, (DateOnly?)date);
        DeserializeSlow((DateTime?)dateTime, date);
        DeserializeSlow((DateTime?)dateTime, (DateOnly?)date);

        // This has the same schema as a DateTime, so no new deserializer is created.
        DeserializeFast(new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)), date);

        DeserializeSlow(dateTime.Ticks.ToString(), date);
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void MemberKeepsDate(DateTime dateTime, DateOnly date) => DeserializeSlow(new WithDateTime(dateTime), new WithDateOnly(date));

    [Theory]
    [MemberData(nameof(Dates))]
    public void NullableMemberKeepsDate(DateTime dateTime, DateOnly date) =>
        DeserializeSlow(new WithNullableDateTime(dateTime), new WithNullableDateOnly(date));

    [Fact]
    public void NullBecomesDefault()
    {
        DeserializeSlow((DateTime?)null, default(DateOnly));
        DeserializeSlow((DateTime?)null, (DateOnly?)null);
    }

    [Fact]
    public void EveryDayNumberIsReadAsDayNumber()
    {
        for (var i = 0; i <= DateOnly.MaxValue.DayNumber; i++)
        {
            Assert.Equal(i, ((long)i).ToDateOnly().DayNumber);
        }
    }

    /// <summary>
    /// A number that is too large to be a day number is a number of ticks, whatever the type of the number is.
    /// </summary>
    [Theory]
    [InlineData(3_652_058, "9999-12-31")]
    [InlineData(3_652_059, "0001-01-01")]
    [InlineData(int.MaxValue, "0001-01-01")]
    public void SizeOfNumberDecides(int number, string date)
    {
        var expected = DateOnly.Parse(date, CultureInfo.InvariantCulture);

        DeserializeSlow(number, expected);
        DeserializeSlow(number, (DateOnly?)expected);
        DeserializeSlow((long?)number, expected);
        DeserializeSlow(new DateTime(number, DateTimeKind.Utc), expected);
    }
}
