namespace Bon.Serializer.Test.BonSerialization.Conversions;

public sealed class StructUnionConversionTest : BonSerializerTestBase
{
    [Fact] public void StructRoundTrip() => RoundTripFast<IShape>(new Square(Int));
    [Fact] public void ClassRoundTrip() => RoundTripFast<IShape>(new Disc(Int));
    [Fact] public void StructToOtherStruct() => DeserializeSlow<IShape, IShapeV2>(new Square(Int), new SquareV2(Int));
    [Fact] public void ClassToOtherClass() => DeserializeSlow<IShape, IShapeV2>(new Disc(Int), new DiscV2(Int));
    [Fact] public void NullToNull() => DeserializeSlow<IShape?, IShapeV2?>(null, null);
}
