namespace Bon.Serializer.Test.BonSerialization;

public sealed class BytesTest : BonSerializerTestBase
{
    // Integer types are serialized with their native number of bytes.

    [Fact]
    public void IntBytes() => GetManualSerializer()
        .WriteFullInt(Int)
        .ShouldBeBodyFor(Int);

    // Except if you serialize an integer directly and it is small enough to fit in a smaller schema.

    [Fact]
    public void SmallIntBytes() => GetManualSerializer()
        .WriteSByte((sbyte)SmallInt)
        .ShouldBeBodyFor(SmallInt);

    // Nullable integer types are serialized using a variable width schema.

    [Fact]
    public void NullableIntBytes() => GetManualSerializer()
        .WriteSignedWholeNumber(NullableInt)
        .ShouldBeBodyFor(NullableInt);

    // A struct does not take up more space than the space of its members.

    [Fact]
    public void HoldsIntBytes() => GetManualSerializer()
        .WriteFullInt(Int)
        .ShouldBeBodyFor(HoldsInt);

    [Fact]
    public void HoldsSmallIntBytes() => GetManualSerializer()
        .WriteFullInt(SmallInt)
        .ShouldBeBodyFor(HoldsSmallInt);

    // A class does not take up more space than the space of its members, except for a nullability byte at the start.
    // Also, if there are no members at all, an extra NULL byte is written.

    [Fact]
    public void EmptyClass_Body() => GetManualSerializer()
        .WriteNotNull()
        .WriteNull()
        .ShouldBeBodyFor(EmptyClass);

    [Fact]
    public void WithInt70_Body() => GetManualSerializer()
        .WriteNotNull()
        .WriteFullInt(70)
        .ShouldBeBodyFor(WithInt70);

    [Fact]
    public void NullClass_Body() => GetManualSerializer()
        .WriteNull()
        .ShouldBeBodyFor(NullWithInt);

    [Fact]
    public void WithDogBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteNotNull()
        .WriteFullInt(WithDog.Dog.Age)
        .ShouldBeBodyFor(WithDog);

    [Fact]
    public void WithNullableDogBytes() => RequireSameSerialization(WithDog, WithNullableDog);

    [Fact]
    public void DefaultWithNullableDogBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteNull()
        .ShouldBeBodyFor(DefaultWithNullableDog);

    // The members of a class are serialized by member ID ascending.

    [Fact]
    public void ThreeIntsScrambledBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteFullInt(ThreeIntsScrambled.Int1)
        .WriteFullInt(ThreeIntsScrambled.Int3)
        .WriteFullInt(ThreeIntsScrambled.Int2)
        .ShouldBeBodyFor(ThreeIntsScrambled);

    // Gaps between the member IDs do not affect the serialization.

    [Fact]
    public void TwoIntsWithGapBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteFullInt(TwoIntsWithGap.Int1)
        .WriteFullInt(TwoIntsWithGap.Int2)
        .ShouldBeBodyFor(TwoIntsWithGap);

    // A nullable struct is serialized exactly like a class.

    [Fact] public void NullableEmptyStructBytes() => RequireSameSerialization(EmptyClass, NullableEmptyStruct);
    [Fact] public void NullableHouseBytes() => RequireSameSerialization(Dog, NullableHouse);
    [Fact] public void NullableHoldsNullableHouseBytes() => RequireSameSerialization(WithDog, NullableHoldsNullableHouse);
    [Fact] public void DefaultHoldsNullableHouseBytes() => RequireSameSerialization(DefaultWithNullableDog, NullableDefaultHoldsNullableHouse);

    // An interface is serialized by writing the ID of the concrete type followed by the concrete type.

    [Fact]
    public void IDogBytes() => GetManualSerializer()
        .WriteCompactInt(DogId)
        .WriteFullInt(Dog.Age)
        .ShouldBeBodyFor(IDog);

    [Fact]
    public void WithIDogBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteCompactInt(DogId)
        .WriteFullInt(Dog.Age)
        .ShouldBeBodyFor(WithIDog);

    [Fact]
    public void RealDefaultIDogBytes() => GetManualSerializer()
        .WriteNull()
        .ShouldBeBodyFor(RealDefaultIDog);

    // An enum is serialized as its underlying type.

    [Fact] public void IntEnumBytes() => RequireSameSerialization((int)IntEnum, IntEnum, shrinkExpected: false);
    [Fact] public void ByteEnumBytes() => RequireSameSerialization((byte)ByteEnum, ByteEnum, shrinkExpected: false);
    [Fact] public void NullableIntEnumBytes() => RequireSameSerialization((int?)NullableIntEnum, NullableIntEnum);
    [Fact] public void NullableByteEnumBytes() => RequireSameSerialization((byte?)NullableByteEnum, NullableByteEnum);

    // An array is serialized by writing the element count followed by the elements.

    [Fact]
    public void IntArrayBytes() => GetManualSerializer()
        .WriteCompactInt(2)
        .WriteFullInt(IntArray[0])
        .WriteFullInt(IntArray[1])
        .ShouldBeBodyFor(IntArray);

    [Fact]
    public void RealDefaultIntArrayBytes() => GetManualSerializer()
        .WriteNull()
        .ShouldBeBodyFor(RealDefaultIntArray);

    [Fact]
    public void ByteArrayBytes() => GetManualSerializer()
        .WriteCompactInt(3)
        .WriteByte(ByteArray[0])
        .WriteByte(ByteArray[1])
        .WriteByte(ByteArray[2])
        .ShouldBeBodyFor(ByteArray);

    [Fact]
    public void WithArrayBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteCompactInt(2)
        .WriteNotNull()
        .WriteFullInt(WithArray[0].Age)
        .WriteNotNull()
        .WriteFullInt(WithArray[1].Age)
        .ShouldBeBodyFor(WithArray);

    [Fact]
    public void AnotherWithArrayOfNullableBytes() => RequireSameSerialization(WithArray, AnotherWithArrayOfNullable);

    [Fact]
    public void WithArrayOfEmptyClassBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteCompactInt(2)
        .WriteNotNull()
        .WriteNull()
        .WriteNotNull()
        .WriteNull()
        .ShouldBeBodyFor(WithArrayOfEmptyClass);

    [Fact]
    public void DefaultWithNullableArrayOfDogsBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteNull()
        .ShouldBeBodyFor(DefaultWithNullableArray);

    // All collection types are serialized exactly the same way.

    [Fact] public void ListBytes() => RequireSameSerialization(Array, List);
    [Fact] public void IListBytes() => RequireSameSerialization(Array, IList);
    [Fact] public void IReadOnlyListBytes() => RequireSameSerialization(Array, IReadOnlyList);
    [Fact] public void ICollectionBytes() => RequireSameSerialization(Array, ICollection);
    [Fact] public void IReadOnlyCollectionBytes() => RequireSameSerialization(Array, IReadOnlyCollection);
    [Fact] public void IEnumerableBytes() => RequireSameSerialization(Array, IEnumerable);

    [Fact] public void WithListBytes() => RequireSameSerialization(WithArray, WithList);
    [Fact] public void WithIListBytes() => RequireSameSerialization(WithArray, WithIList);
    [Fact] public void WithIReadOnlyListBytes() => RequireSameSerialization(WithArray, WithIReadOnlyList);
    [Fact] public void WithICollectionBytes() => RequireSameSerialization(WithArray, WithICollection);
    [Fact] public void WithIReadOnlyCollectionBytes() => RequireSameSerialization(WithArray, WithIReadOnlyCollection);
    [Fact] public void WithIEnumerableBytes() => RequireSameSerialization(WithArray, WithIEnumerable);

    // A dictionary is serialized by writing the element count followed by the elements.

    [Fact]
    public void DictionaryBytes() => GetManualSerializer()
        .WriteCompactInt(1)
        .WriteFullInt(Int)
        .WriteNotNull()
        .WriteFullInt(Dog.Age)
        .ShouldBeBodyFor(Dictionary);

    [Fact]
    public void RealDefaultDictionaryBytes() => GetManualSerializer()
        .WriteNull()
        .ShouldBeBodyFor(RealDefaultDictionary);

    [Fact]
    public void WithDictionaryBytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteCompactInt(1)
        .WriteFullInt(Int)
        .WriteNotNull()
        .WriteFullInt(Dog.Age)
        .ShouldBeBodyFor(WithDictionary);

    // A 2-tuple is serialized by writing the two elements.

    [Fact]
    public void IntTuple2Bytes() => GetManualSerializer()
        .WriteFullInt(Int)
        .WriteFullInt(OtherInt)
        .ShouldBeBodyFor(IntTuple2);

    [Fact]
    public void NullableIntTuple2Bytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteFullInt(Int)
        .WriteFullInt(OtherInt)
        .ShouldBeBodyFor(NullableIntTuple2);

    [Fact]
    public void DefaultNullableIntTuple2Bytes() => GetManualSerializer()
        .WriteNull()
        .ShouldBeBodyFor(DefaultNullableIntTuple2);

    [Fact]
    public void WithTuple2Bytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteNotNull()
        .WriteFullInt(Dog.Age)
        .WriteFullInt(Int)
        .ShouldBeBodyFor(WithTuple2);

    [Fact]
    public void WithNullableTuple2Bytes() => GetManualSerializer()
        .WriteNotNull()
        .WriteNotNull()
        .WriteNotNull()
        .WriteFullInt(Dog.Age)
        .WriteFullInt(Int)
        .ShouldBeBodyFor(WithNullableTuple2);

    // byte?, ushort?, uint?, ulong? are serialized in the same way.

    [Fact] public void NullableByteBytes() => RequireSameSerialization((ulong?)NullableByte, NullableByte);
    [Fact] public void NullableUShortBytes() => RequireSameSerialization((ulong?)NullableUShort, NullableUShort);
    [Fact] public void NullableUIntBytes() => RequireSameSerialization((ulong?)NullableUInt, NullableUInt);

    // char and char? have their own schema type, but the body is the same as that of a ulong?.

    [Fact] public void CharBytes() => Assert.Equal([(byte)SchemaType.Char, 0x61], BonSerializer.Serialize('a'));
    [Fact] public void TwoByteCharBytes() => Assert.Equal([(byte)SchemaType.Char, 0x81, 0x00], BonSerializer.Serialize('\u0100'));
    [Fact] public void ThreeByteCharBytes() => Assert.Equal([(byte)SchemaType.Char, 0xC0, 0xFF, 0xFF], BonSerializer.Serialize(char.MaxValue));
    [Fact] public void NullableCharBytes() => Assert.Equal([(byte)SchemaType.Char, 0x61], BonSerializer.Serialize((char?)'a'));
    [Fact] public void DefaultNullableCharBytes() => Assert.Equal([(byte)SchemaType.Char, 0xFF], BonSerializer.Serialize((char?)null));

    // DateOnly and DateOnly? have their own schema type, but the body is the same as that of a ulong? with the day number.

    [Fact] public void DateOnlyBytes() => Assert.Equal([(byte)SchemaType.Date, 0xCB, 0xB4, 0x46], BonSerializer.Serialize(DateOnly.FromDayNumber(0x0B46B4)));
    [Fact] public void MinDateOnlyBytes() => Assert.Equal([(byte)SchemaType.Date, 0x00], BonSerializer.Serialize(DateOnly.MinValue));
    [Fact] public void MaxDateOnlyBytes() => Assert.Equal([(byte)SchemaType.Date, 0xE0, 0xDA, 0xB9, 0x37, 0x00], BonSerializer.Serialize(DateOnly.MaxValue));
    [Fact] public void NullableDateOnlyBytes() => Assert.Equal([(byte)SchemaType.Date, 0xCB, 0xB4, 0x46], BonSerializer.Serialize((DateOnly?)DateOnly.FromDayNumber(0x0B46B4)));
    [Fact] public void DefaultNullableDateOnlyBytes() => Assert.Equal([(byte)SchemaType.Date, 0xFF], BonSerializer.Serialize((DateOnly?)null));

    // sbyte?, short?, int?, long? are serialized in the same way.

    [Fact] public void NullableSByteBytes() => RequireSameSerialization((long?)NullableSByte, NullableSByte);
    [Fact] public void NullableShortBytes() => RequireSameSerialization((long?)NullableShort, NullableShort);
    [Fact] public void NullableIntBytes1() => RequireSameSerialization((long?)NullableInt, NullableInt);

    // Assert.Equal cannot be used for the decimals themselves, because for example 1.0 and 1.00 are equal.
    [Fact]
    public void AllBitsOfDecimals()
    {
        decimal[] values = [0, -0.0m, 1.0m, 1.00m, -1.5m, decimal.MaxValue, decimal.MinValue, new(1, 2, 3, true, 28)];

        var result = BonSerializer.Deserialize<decimal[]>(BonSerializer.Serialize(values))!;

        Assert.Equal(values.Select(decimal.GetBits), result.Select(decimal.GetBits));
    }

    [Fact]
    public void DecimalWithTooManyDecimalPlacesFails()
    {
        var bytes = BonSerializer.Serialize(1m);
        bytes[^2] = 29;

        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.Deserialize<decimal>(bytes));

        Assert.Equal("Invalid decimal. It has 29 decimal places, but the maximum is 28.", exception.Message);
    }

    // Guid and Guid? have their own schema type, but the body is the same as that of a byte array.

    [Fact]
    public void GuidBytes()
    {
        var guid = new Guid("01020304-0506-0708-090a-0b0c0d0e0fff");
        byte[] expected = [(byte)SchemaType.Guid, 0x10, 4, 3, 2, 1, 6, 5, 8, 7, 9, 10, 11, 12, 13, 14, 15, 255];

        Assert.Equal(expected, BonSerializer.Serialize(guid));
        Assert.Equal(expected, BonSerializer.Serialize((Guid?)guid));
        Assert.Equal([(byte)SchemaType.Guid, 0xFF], BonSerializer.Serialize((Guid?)null));
    }

    // DateTime, DateTimeOffset, TimeSpan, TimeOnly are serialized as long.

    [Fact] public void DateTimeBytes() => RequireSameSerialization(TestHelper.DateTime.ToUniversalTime().Ticks, TestHelper.DateTime, shrinkExpected: false);
    [Fact] public void DateTimeOffsetBytes() => RequireSameSerialization(TestHelper.DateTimeOffset.UtcTicks, TestHelper.DateTimeOffset, shrinkExpected: false);
    [Fact] public void TimeSpanBytes() => RequireSameSerialization(TestHelper.TimeSpan.Ticks, TestHelper.TimeSpan, shrinkExpected: false);
    [Fact] public void TimeOnlyBytes() => RequireSameSerialization(TestHelper.TimeOnly.Ticks, TestHelper.TimeOnly, shrinkExpected: false);

    // If you serialize an integer type directly, its schema is implicit.

    [Fact]
    public void ByteMessage() => GetManualSerializer()
        .WriteByteMessage(Byte)
        .ShouldBeMessageFor(Byte);

    [Fact]
    public void UShortMessage() => GetManualSerializer()
        .WriteUShortMessage(UShort)
        .ShouldBeMessageFor(UShort);

    [Fact]
    public void UIntMessage() => GetManualSerializer()
        .WriteUIntMessage(UInt)
        .ShouldBeMessageFor(UInt);

    [Fact]
    public void ULongMessage() => GetManualSerializer()
        .WriteULongMessage(ULong)
        .ShouldBeMessageFor(ULong);

    // If an integer is small enough then it is serialized using a smaller schema.

    [Fact] public void UShortAsByte() => RequireSameSerialization(Byte, (ushort)Byte);
    [Fact] public void UIntAsByte() => RequireSameSerialization(Byte, (uint)Byte);
    [Fact] public void ULongAsByte() => RequireSameSerialization(Byte, (ulong)Byte);
    [Fact] public void UIntAsUShort() => RequireSameSerialization(UShort, (uint)UShort);
    [Fact] public void ULongAsUShort() => RequireSameSerialization(UShort, (ulong)UShort);
    [Fact] public void ULongAsUInt() => RequireSameSerialization(UInt, (ulong)UInt);

    [Fact]
    public void LargestNumberOfEachSizeUsesThatSize()
    {
        RequireSize(1, byte.MaxValue);
        RequireSize(2, byte.MaxValue + 1);
        RequireSize(2, ushort.MaxValue);
        RequireSize(4, ushort.MaxValue + 1);
        RequireSize(4, uint.MaxValue);
        RequireSize(8, uint.MaxValue + 1UL);

        // The first byte is the header.
        void RequireSize(int expected, ulong value) => Assert.Equal(1 + expected, BonSerializer.Serialize(value).Length);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, sbyte.MinValue)]
    [InlineData(2, sbyte.MinValue - 1)]
    [InlineData(1, byte.MaxValue)]
    [InlineData(2, byte.MaxValue + 1)]
    [InlineData(2, short.MinValue)]
    [InlineData(4, short.MinValue - 1)]
    [InlineData(2, short.MaxValue)]
    [InlineData(2, short.MaxValue + 1)]
    [InlineData(2, ushort.MaxValue)]
    [InlineData(4, ushort.MaxValue + 1)]
    [InlineData(4, int.MinValue)]
    [InlineData(8, int.MinValue - 1L)]
    [InlineData(4, int.MaxValue)]
    [InlineData(4, int.MaxValue + 1L)]
    [InlineData(4, uint.MaxValue)]
    [InlineData(8, uint.MaxValue + 1L)]
    public void SignedNumberUsesTheSmallestSize(int expected, long value) =>
        Assert.Equal(1 + expected, BonSerializer.Serialize(value).Length);

    [Theory]
    [InlineData(sbyte.MaxValue)]
    [InlineData(sbyte.MinValue)]
    public void SByteMessage(sbyte value) => GetManualSerializer()
        .WriteSByteMessage(value)
        .ShouldBeMessageFor(value);

    [Theory]
    [InlineData(short.MaxValue)]
    [InlineData(short.MinValue)]
    public void ShortMessage(short value) => GetManualSerializer()
        .WriteShortMessage(value)
        .ShouldBeMessageFor(value);

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void IntMessage(int value) => GetManualSerializer()
        .WriteIntMessage(value)
        .ShouldBeMessageFor(value);

    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void LongMessage(long value) => GetManualSerializer()
        .WriteLongMessage(value)
        .ShouldBeMessageFor(value);

    [Fact] public void ShortAsByte() => RequireSameSerialization(Byte, (short)Byte);
    [Fact] public void IntAsByte() => RequireSameSerialization(Byte, (int)Byte);
    [Fact] public void LongAsByte() => RequireSameSerialization(Byte, (long)Byte);
    [Fact] public void IntAsShort() => RequireSameSerialization(Short, (int)Short);
    [Fact] public void LongAsShort() => RequireSameSerialization(Short, (long)Short);
    [Fact] public void LongAsInt() => RequireSameSerialization(Int, (long)Int);

    [Theory]
    [InlineData(sbyte.MaxValue + 1)]
    [InlineData(byte.MaxValue)]
    public void SignedAsByte(int value)
    {
        RequireSameSerialization((byte)value, (short)value);
        RequireSameSerialization((byte)value, value);
        RequireSameSerialization((byte)value, (long)value);
        RoundTripSlow(value);
    }

    [Theory]
    [InlineData(short.MaxValue + 1)]
    [InlineData(ushort.MaxValue)]
    public void SignedAsUShort(int value)
    {
        RequireSameSerialization((ushort)value, value);
        RequireSameSerialization((ushort)value, (long)value);
        RoundTripSlow(value);
    }

    [Theory]
    [InlineData(int.MaxValue + 1L)]
    [InlineData(uint.MaxValue)]
    public void LongAsUInt(long value)
    {
        RequireSameSerialization((uint)value, value);
        RoundTripSlow(value);
    }

    // If a signed and an unsigned schema of the same size both fit, then the one that corresponds to the type is used.

    [Fact] public void ShortAsSByte() => RequireSameSerialization(SByte, (short)SByte);
    [Fact] public void IntAsSByte() => RequireSameSerialization(SByte, (int)SByte);
    [Fact] public void LongAsSByte() => RequireSameSerialization(SByte, (long)SByte);
    [Fact] public void UnsignedAsByte() => RequireSameSerialization((byte)SByte, (uint)SByte);

    [Fact] public void NegativeShortAsSByte() => RequireSameSerialization(NegativeSByte, (short)NegativeSByte);
    [Fact] public void NegativeIntAsSByte() => RequireSameSerialization(NegativeSByte, (int)NegativeSByte);
    [Fact] public void NegativeLongAsSByte() => RequireSameSerialization(NegativeSByte, (long)NegativeSByte);
    [Fact] public void NegativeIntAsShort() => RequireSameSerialization(NegativeShort, (int)NegativeShort);
    [Fact] public void NegativeLongAsShort() => RequireSameSerialization(NegativeShort, (long)NegativeShort);
    [Fact] public void NegativeLongAsInt() => RequireSameSerialization(NegativeInt, (long)NegativeInt);
}
