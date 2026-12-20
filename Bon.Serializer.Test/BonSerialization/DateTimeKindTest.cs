namespace Bon.Serializer.Test.BonSerialization;

public sealed class DateTimeKindTest : BonSerializerTestBase
{
    // A DateTime is serialized as UTC ticks. The kind is not stored, so the result is always of kind Utc.
    // Unspecified values are taken to be UTC, so that the result does not depend on the time zone of the machine.
    // These tests hold in every time zone.

    private static readonly DateTime UtcValue = new(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime UnspecifiedValue = new(2020, 1, 1, 12, 0, 0, DateTimeKind.Unspecified);
    private static readonly DateTime LocalValue = new(2020, 7, 1, 12, 0, 0, DateTimeKind.Local);

    [Fact] public void UtcKeepsTicksAndKind() => AssertResult(UtcValue, UtcValue.Ticks);
    [Fact] public void UnspecifiedIsTakenToBeUtc() => AssertResult(UnspecifiedValue, UnspecifiedValue.Ticks);
    [Fact] public void LocalIsConvertedToUtc() => AssertResult(LocalValue, LocalValue.ToUniversalTime().Ticks);

    [Fact] public void NullableUtcKeepsTicksAndKind() => AssertNullableResult(UtcValue, UtcValue.Ticks);
    [Fact] public void NullableUnspecifiedIsTakenToBeUtc() => AssertNullableResult(UnspecifiedValue, UnspecifiedValue.Ticks);
    [Fact] public void NullableLocalIsConvertedToUtc() => AssertNullableResult(LocalValue, LocalValue.ToUniversalTime().Ticks);

    [Fact] public void UnspecifiedMemberIsTakenToBeUtc() => AssertMemberResult(new WithDateTime(UnspecifiedValue), UnspecifiedValue.Ticks);
    [Fact] public void LocalMemberIsConvertedToUtc() => AssertMemberResult(new WithDateTime(LocalValue), LocalValue.ToUniversalTime().Ticks);

    [Fact] public void UnspecifiedAndUtcWithSameTicksSerializeIdentically() =>
        RequireSameSerialization(UtcValue, UnspecifiedValue);

    [Fact] public void DefaultDateTimeRoundTrips() => Assert.Equal(default, Serialize(default(DateTime)).DeserializeSlow<DateTime>());

    private void AssertResult(DateTime value, long expectedTicks)
    {
        var result = Serialize(value).DeserializeSlow<DateTime>();

        Assert.Equal(expectedTicks, result.Ticks);
        Assert.Equal(DateTimeKind.Utc, result.Kind);
    }

    private void AssertNullableResult(DateTime value, long expectedTicks)
    {
        var result = Serialize<DateTime?>(value).DeserializeSlow<DateTime?>();

        Assert.NotNull(result);
        Assert.Equal(expectedTicks, result.Value.Ticks);
        Assert.Equal(DateTimeKind.Utc, result.Value.Kind);
    }

    private void AssertMemberResult(WithDateTime value, long expectedTicks)
    {
        var result = Serialize(value).DeserializeFast<WithDateTime>();

        Assert.NotNull(result);
        Assert.Equal(expectedTicks, result.DateTime.Ticks);
        Assert.Equal(DateTimeKind.Utc, result.DateTime.Kind);
    }
}
