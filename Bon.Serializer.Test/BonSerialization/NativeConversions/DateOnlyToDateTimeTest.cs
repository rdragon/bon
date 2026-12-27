namespace Bon.Serializer.Test.BonSerialization.NativeConversions;

/// <summary>
/// A DateOnly is stored as a number of days and a DateTime as a number of ticks. The date should be kept anyway.
/// </summary>
public sealed class DateOnlyToDateTimeTest : BonSerializerTestBase
{
    public static TheoryData<DateOnly> Dates => new() { DateOnly.MinValue, new(1, 1, 2), new(2024, 2, 29), DateOnly.MaxValue };

    /// <summary>
    /// These numbers of ticks are also valid day numbers, except the last one.
    /// </summary>
    public static TheoryData<long> SmallTicks => new() { 0, 1, 10_000, DateOnly.MaxValue.DayNumber, DateOnly.MaxValue.DayNumber + 1 };

    [Theory]
    [MemberData(nameof(Dates))]
    public void KeepsDate(DateOnly date)
    {
        var dateTime = date.ToDateTime(default, DateTimeKind.Utc);
        var dateTimeOffset = new DateTimeOffset(dateTime);

        DeserializeSlow(date, dateTime);
        DeserializeSlow(date, (DateTime?)dateTime);
        DeserializeSlow(date, dateTimeOffset);
        DeserializeSlow(date, (DateTimeOffset?)dateTimeOffset);

        // This has the same schema as a DateOnly, so no new deserializer is created.
        DeserializeFast((DateOnly?)date, dateTime);
        DeserializeFast((DateOnly?)date, (DateTime?)dateTime);
        DeserializeFast((DateOnly?)date, dateTimeOffset);
        DeserializeFast((DateOnly?)date, (DateTimeOffset?)dateTimeOffset);
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void MemberKeepsDate(DateOnly date) =>
        DeserializeSlow(new WithDateOnly(date), new WithDateTime(date.ToDateTime(default, DateTimeKind.Utc)));

    [Theory]
    [MemberData(nameof(Dates))]
    public void NullableMemberKeepsDate(DateOnly date) =>
        DeserializeSlow(new WithNullableDateOnly(date), new WithNullableDateTime(date.ToDateTime(default, DateTimeKind.Utc)));

    [Fact]
    public void NullBecomesDefault()
    {
        DeserializeSlow((DateOnly?)null, default(DateTime));
        DeserializeSlow((DateOnly?)null, (DateTime?)null);
        DeserializeSlow((DateOnly?)null, default(DateTimeOffset));
        DeserializeSlow((DateOnly?)null, (DateTimeOffset?)null);
    }

    [Theory]
    [MemberData(nameof(SmallTicks))]
    public void SmallNumberOfTicksIsReadExactly(long ticks)
    {
        var dateTime = new DateTime(ticks, DateTimeKind.Utc);
        var dateTimeOffset = new DateTimeOffset(dateTime);

        DeserializeSlow(dateTime, dateTime);
        DeserializeSlow(dateTime, (DateTime?)dateTime);
        DeserializeSlow(dateTime, dateTimeOffset);
        DeserializeSlow((DateTime?)dateTime, dateTime);
        DeserializeSlow((DateTime?)dateTime, (DateTime?)dateTime);
        DeserializeSlow((DateTimeOffset?)dateTimeOffset, (DateTimeOffset?)dateTimeOffset);
        DeserializeFast(new WithDateTime(dateTime), new WithDateTime(dateTime));
        DeserializeFast(new WithNullableDateTime(dateTime), new WithNullableDateTime(dateTime));
        DeserializeFast(new WithNullableDateTimeOffset(dateTimeOffset), new WithNullableDateTimeOffset(dateTimeOffset));
    }

    /// <summary>
    /// The result should not depend on the type of the number.
    /// </summary>
    [Theory]
    [MemberData(nameof(SmallTicks))]
    public void NumberIsANumberOfTicks(long ticks)
    {
        var dateTime = new DateTime(ticks, DateTimeKind.Utc);

        DeserializeSlow(ticks, dateTime);
        DeserializeSlow(ticks, (DateTime?)dateTime);
        DeserializeSlow((long?)ticks, dateTime);
        DeserializeSlow((decimal)ticks, dateTime);
        DeserializeSlow(ticks, dateTime, ForbidSchemaTypeOptimization);
        DeserializeSlow((double)ticks, dateTime);
        DeserializeSlow(ticks.ToString(), dateTime);
    }
}
