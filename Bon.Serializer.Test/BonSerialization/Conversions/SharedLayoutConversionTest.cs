namespace Bon.Serializer.Test.BonSerialization.Conversions;

/// <summary>
/// Types with a different C# type but the same schema type share a layout. The message is then read by the generated code of the
/// target type, without a conversion step. So that code must be able to read every value that the schema type allows.
/// </summary>
public sealed class SharedLayoutConversionTest : BonSerializerTestBase
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(255, true)]
    public void ByteMemberToBoolMember(byte value, bool expected) => DeserializeFast(new WithByte(value), new WithBool(expected));

    /// <summary>
    /// The number takes up a variable amount of bytes, so reading too few bytes would also corrupt the next member.
    /// </summary>
    [Theory]
    [InlineData(null, null)]
    [InlineData(0u, false)]
    [InlineData(1u, true)]
    [InlineData(2u, true)]
    [InlineData(127u, true)]
    [InlineData(128u, true)]
    [InlineData(256u, true)]
    [InlineData(uint.MaxValue, true)]
    public void NullableNumberMemberToNullableBoolMember(uint? value, bool? expected) =>
        DeserializeFast(new WithNullableUIntAndInt(value, Int), new WithNullableBoolAndInt(expected, Int));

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
