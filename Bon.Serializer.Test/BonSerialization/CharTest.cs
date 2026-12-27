namespace Bon.Serializer.Test.BonSerialization;

// Bookmark 659516266 (native serialization)
public sealed class CharTest : BonSerializerTestBase
{
    [Fact] public void SkipChar() => DeserializeSlow(WithChar, 0);
    [Fact] public void SkipNullableChar() => DeserializeSlow(WithNullableChar, 0);
    [Fact] public void SkipDefaultNullableChar() => DeserializeSlow(DefaultWithNullableChar, 0);

    [Fact] public void DefaultNullableCharRoundTrip() => RoundTripFast(DefaultNullableChar);
    [Fact] public void DefaultWithNullableCharRoundTrip() => RoundTripFast(DefaultWithNullableChar);

    [Fact] public void CharRoundTrip() => RoundTripSlow(Char);
    [Fact] public void NullableCharRoundTrip() => RoundTripFast(NullableChar);
    [Fact] public void WithCharRoundTrip() => RoundTripFast(WithChar);
    [Fact] public void WithNullableCharRoundTrip() => RoundTripFast(WithNullableChar);

    [Fact] public void ByteToChar() => DeserializeSlow((byte)Char, Char);
    [Fact] public void NullableByteToNullableChar() => DeserializeSlow((byte?)Char, NullableChar);
    [Fact] public void WholeNumberToChar() => DeserializeSlow((ulong?)65, 'A');

    [Theory]
    [InlineData('A', "A")]
    [InlineData('5', "5")]
    [InlineData(' ', " ")]
    [InlineData('\0', "\0")]
    [InlineData('\u20AC', "\u20AC")]
    public void CharAndStringAreInterchangeable(char value, string text)
    {
        DeserializeSlow(value, text);
        DeserializeFast((char?)value, text);
        DeserializeSlow(text, value);
        DeserializeSlow(text, (char?)value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("65")]
    [InlineData(" A")]
    [InlineData("\U0001F600")]
    public void StringThatIsNotOneCharBecomesDefault(string? text)
    {
        DeserializeSlow(text, '\0');
        DeserializeSlow(text, (char?)null);
    }

    [Fact]
    public void NullCharBecomesDefault()
    {
        DeserializeSlow((char?)null, (string?)null);
        DeserializeSlow((char?)null, '\0');
        DeserializeSlow((char?)null, 0);
        DeserializeSlow((char?)null, (int?)null);
        DeserializeSlow((char?)null, (bool?)null);
    }

    [Fact]
    public void CharToNumberGivesTheCharacterCode()
    {
        DeserializeSlow('A', 65);
        DeserializeFast('5', 53);
        DeserializeSlow('A', (long?)65);
        DeserializeSlow('A', 65.0);
        DeserializeSlow('A', 65m);
        DeserializeSlow('\u0100', byte.MaxValue);
        DeserializeSlow(char.MaxValue, short.MaxValue);
        DeserializeSlow('A', true);
        DeserializeFast('\0', false);
    }

    [Fact]
    public void NumberToCharUsesTheClosestCharacterCode()
    {
        DeserializeSlow(65.9, 'A');
        DeserializeSlow(-1, '\0');
        DeserializeSlow(65536, char.MaxValue);
    }

    [Fact] public void WithCharToWithNullableString() => DeserializeSlow(new WithChar('A'), new WithNullableString("A"));
    [Fact] public void WithNullableStringToWithChar() => DeserializeSlow(new WithNullableString("A"), new WithChar('A'));
}
