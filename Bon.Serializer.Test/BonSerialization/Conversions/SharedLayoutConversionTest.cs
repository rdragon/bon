namespace Bon.Serializer.Test.BonSerialization.Conversions;

/// <summary>
/// Types with a different C# type but the same schema type share a layout. The message is then read by the generated code of the
/// target type, without a conversion step. So that code must be able to read every value that the schema type allows.
/// </summary>
public sealed class SharedLayoutConversionTest : BonSerializerTestBase
{
    [Theory]
    [InlineData(0L)]
    [InlineData(TimeSpan.TicksPerDay - 1)]
    public void TimeSpanMemberToTimeOnlyMember(long ticks) =>
        DeserializeFast(new WithTimeSpan(new TimeSpan(ticks)), new WithTimeOnly(new TimeOnly(ticks)));

    [Theory]
    [InlineData(-1L)]
    [InlineData(TimeSpan.TicksPerDay)]
    [InlineData(long.MaxValue)]
    public void TimeSpanMemberThatIsNotATimeOnlyBecomesDefault(long ticks) =>
        DeserializeFast(new WithTimeSpan(new TimeSpan(ticks)), new WithTimeOnly(default));
}
