namespace Bon.Serializer.Test.BonSerialization.Conversions;

public sealed class EnumConversionTest : BonSerializerTestBase
{
    [Fact] public void ByteEnumToIntEnum() => DeserializeSlow(ByteEnum.A, IntEnum.A);
    [Fact] public void IntEnumToByteEnum() => DeserializeSlow(IntEnum.A, ByteEnum.A);

    [Fact] public void OutOfRangeEnumValue() => RoundTripFast((IntEnum)999);

    [Fact] public void StringToEnum1() => DeserializeSlow("169", IntEnum.A);

    [Theory]
    [InlineData("Tuesday", DayOfWeek.Tuesday)]
    [InlineData("tuesday", DayOfWeek.Tuesday)]
    [InlineData(" Tuesday ", DayOfWeek.Tuesday)]
    [InlineData("2", DayOfWeek.Tuesday)]
    [InlineData("2.9", DayOfWeek.Tuesday)]
    [InlineData("99", (DayOfWeek)99)]
    [InlineData("Tue", null)]
    [InlineData("Monday, Tuesday", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void StringToEnum(string? text, DayOfWeek? expected)
    {
        DeserializeSlow(text, expected);
        DeserializeSlow(text, expected ?? default);
    }

    [Fact] public void NumericStringThatDoesNotFitInEnum() => DeserializeSlow("300", (ByteEnum)255);

    [Fact]
    public void StringToFlagsEnum() =>
        DeserializeSlow("Read, Write", new WithFlags(FileAccess.ReadWrite).Value);

    [Fact]
    public void ExactEnumNameIsPreferred()
    {
        DeserializeSlow("a", TrickyNames.a);
        DeserializeFast("A", TrickyNames.A);
        DeserializeFast("Infinity", TrickyNames.Infinity);
    }

    [Fact] public void StringMemberIsReadAsEnum() => DeserializeSlow(new WithNullableString("Monday"), new WithDayOfWeek(DayOfWeek.Monday));
}

public enum TrickyNames { None, A, a, Infinity }

[BonObject] public sealed record class WithFlags([property: BonMember(1)] FileAccess Value);

[BonObject] public sealed record class WithTrickyNames([property: BonMember(1)] TrickyNames Value);
