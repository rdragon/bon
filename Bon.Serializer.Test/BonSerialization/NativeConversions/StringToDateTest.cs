namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

/// <summary>
/// A string with a number is converted like that number. Any other string is parsed as a date or time.
/// </summary>
public sealed class StringToDateTest : BonSerializerTestBase
{
    private static readonly DateTime Afternoon = new(2024, 1, 2, 14, 30, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("2024-01-02T14:30:00Z")]
    [InlineData("2024-01-02T14:30:00.0000000Z")]
    [InlineData("2024-01-02T14:30:00")]
    [InlineData("2024-01-02 14:30")]
    [InlineData(" 2024-01-02 14:30 ")]
    [InlineData("2024-01-02T16:30:00+02:00")]
    [InlineData("2024-01-02 16:30+02:00")]
    [InlineData("638398026000000000")]
    public void StringToDate(string text)
    {
        DeserializeSlow(text, Afternoon);
        DeserializeSlow(text, (DateTime?)Afternoon);
        DeserializeSlow(text, new DateTimeOffset(Afternoon));
        DeserializeSlow(text, (DateTimeOffset?)new DateTimeOffset(Afternoon));
        DeserializeSlow(text, new DateOnly(2024, 1, 2));
        DeserializeSlow(text, (DateOnly?)new DateOnly(2024, 1, 2));

        Assert.Equal(DateTimeKind.Utc, Serialize(text).DeserializeFast<DateTime>().Kind);
        Assert.Equal(TimeSpan.Zero, Serialize(text).DeserializeFast<DateTimeOffset>().Offset);
    }

    [Fact]
    public void DateWithoutTimeIsMidnightUtc()
    {
        DeserializeSlow("2024-01-02", Afternoon.Date);
        DeserializeSlow("2024-01-02", new DateTimeOffset(Afternoon.Date));
        DeserializeSlow("2024-01-02", new DateOnly(2024, 1, 2));
        DeserializeFast("738886", new DateOnly(2024, 1, 2));
    }

    [Theory]
    [InlineData("2024-01-02T00:00:00+02:00")]
    [InlineData("2024-01-02T23:00:00-02:00")]
    [InlineData(" 2024-01-02T23:59:59 ")]
    public void DateOnlyIsTheDateAsWritten(string text) => DeserializeSlow(text, new DateOnly(2024, 1, 2));

    [Theory]
    [InlineData("0001-01-01T00:00:00+02:00")]
    [InlineData(" 0001-01-01 13:59+14:00 ")]
    public void DateBeforeFirstDateInUtcBecomesFirstDate(string text) => CheckLimit(text, DateTimeOffset.MinValue);

    [Theory]
    [InlineData("9999-12-31T23:59:59-02:00")]
    [InlineData("9999-12-31T23:59:59.9999999-05:00")]
    [InlineData(" 9999-12-31 10:00-14:00 ")]
    public void DateAfterLastDateInUtcBecomesLastDate(string text) => CheckLimit(text, DateTimeOffset.MaxValue);

    private void CheckLimit(string text, DateTimeOffset expected)
    {
        DeserializeSlow(text, expected);
        DeserializeSlow(text, (DateTimeOffset?)expected);
        DeserializeSlow(text, expected.UtcDateTime);
        DeserializeSlow(text, (DateTime?)expected.UtcDateTime);
        DeserializeSlow(text, DateOnly.FromDateTime(expected.UtcDateTime));
        DeserializeSlow(text, (DateOnly?)DateOnly.FromDateTime(expected.UtcDateTime));

        Assert.Equal(DateTimeKind.Utc, Serialize(text).DeserializeFast<DateTime>().Kind);
    }

    [Fact]
    public void FirstAndLastDayThatFitInUtcAreNotChanged()
    {
        DeserializeSlow("0001-01-01T03:00:00+02:00", new DateTime(1, 1, 1, 1, 0, 0, DateTimeKind.Utc));
        DeserializeFast("9999-12-31T20:00:00-02:00", new DateTime(9999, 12, 31, 22, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void DateOnlyIsReadAsDateString()
    {
        var date = new DateOnly(2024, 1, 2);

        DeserializeSlow(date, "2024-01-02");
        DeserializeFast((DateOnly?)date, "2024-01-02");
        DeserializeFast((DateOnly?)null, (string?)null);
    }

    [Fact]
    public void StringToTime()
    {
        DeserializeSlow("14:30", new TimeOnly(14, 30));
        DeserializeSlow(" 14:30:05.5 ", (TimeOnly?)new TimeOnly(14, 30, 5, 500));
        DeserializeSlow("14:30", new TimeSpan(14, 30, 0));
        DeserializeFast("14:30:05.5", new TimeSpan(0, 14, 30, 5, 500));
        DeserializeSlow("-1.02:03:04", (TimeSpan?)-new TimeSpan(1, 2, 3, 4));
        DeserializeFast(" 14:30:00\r\n", new TimeSpan(14, 30, 0));
        DeserializeFast("\u00a014:30:00\n", new TimeOnly(14, 30));
        DeserializeFast("\u00a014:30:00\n", new TimeSpan(14, 30, 0));
        DeserializeFast("23:59:59.9999999", TimeOnly.MaxValue);
        DeserializeFast("522000000000", new TimeOnly(14, 30));
        DeserializeFast("5", new TimeSpan(5));
    }

    [Theory]
    [InlineData("2024", 2024)]
    [InlineData("20240102", 20240102)]
    [InlineData("3.7", 3)]
    public void NumericStringIsConvertedLikeTheNumber(string text, long ticks) =>
        DeserializeSlow(text, new DateTime(ticks, DateTimeKind.Utc));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("Tuesday")]
    [InlineData("-1")]
    [InlineData("NaN")]
    [InlineData("2024-13-01")]
    [InlineData("2024-1-2")]
    [InlineData("9:30")]
    [InlineData("14:30:00.12345678")]
    [InlineData("24:00")]
    [InlineData("24:00:00")]
    [InlineData("14:60")]
    [InlineData("2024-01-02T14:30:00.12345678Z")]
    [InlineData("01/02/2024")]
    [InlineData("1,5")]
    [InlineData("12-30")]
    [InlineData("May 5")]
    [InlineData("31 May")]
    [InlineData("Dec 12 21:21")]
    [InlineData("99999999999999999999")]
    [InlineData("0000-01-01")]
    [InlineData("2024-01-02T24:00:00")]
    [InlineData("2024-01-02 24:00")]
    [InlineData("9999-12-31T24:00:00")]
    [InlineData("9999-12-31T24:00:00+02:00")]
    [InlineData("0001-01-01T25:00:00+02:00")]
    [InlineData("9999-12-31T25:00:00")]
    [InlineData("9999-12-31T23:59:59-15:00")]
    public void OtherStringBecomesDefault(string? text)
    {
        DeserializeSlow(text, default(DateTime));
        DeserializeSlow(text, (DateTime?)null);
        DeserializeSlow(text, default(DateTimeOffset));
        DeserializeSlow(text, (DateTimeOffset?)null);
        DeserializeSlow(text, default(DateOnly));
        DeserializeSlow(text, (DateOnly?)null);
        DeserializeSlow(text, default(TimeOnly));
        DeserializeSlow(text, (TimeOnly?)null);

        Assert.Equal(DateTimeKind.Utc, Serialize(text).DeserializeFast<DateTime>().Kind);
    }

    [Fact]
    public void TimeWithoutDateIsNotADate()
    {
        DeserializeSlow("14:30", (DateTime?)null);
        DeserializeSlow("14:30", (DateTimeOffset?)null);
        DeserializeSlow("14:30", (DateOnly?)null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("2024-01-02")]
    [InlineData("24:00:00")]
    [InlineData("30:15:00")]
    [InlineData("10675200.00:00:00")]
    [InlineData("9:30")]
    [InlineData("14:30:00.12345678")]
    public void StringThatIsNotATimeSpanBecomesDefault(string? text)
    {
        DeserializeSlow(text, default(TimeSpan));
        DeserializeSlow(text, (TimeSpan?)null);
    }

    [Fact]
    public void DatesAndTimesSurviveBeingReadAsStrings()
    {
        RoundTripViaString(Afternoon);
        RoundTripViaString(new DateTimeOffset(Afternoon));
        RoundTripViaString(new DateOnly(2024, 1, 2));
        RoundTripViaString(new TimeOnly(14, 30));
        RoundTripViaString(new TimeSpan(-5));
    }

    private void RoundTripViaString<T>(T value)
    {
        var text = BonSerializer.Deserialize<string>(BonSerializer.Serialize(value));

        Assert.Equal(value, BonSerializer.Deserialize<T>(BonSerializer.Serialize(text)));
    }

    [Fact]
    public void StringMemberIsReadAsDateTime() =>
        DeserializeSlow(new WithNullableString("2024-01-02 14:30"), new WithDateTime(Afternoon));
}
