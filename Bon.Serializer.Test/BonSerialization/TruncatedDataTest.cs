namespace Bon.Serializer.Test.BonSerialization;

public sealed class TruncatedDataTest : BonSerializerTestBase
{
    // Deserializing truncated data should always fail, also for byte arrays.
    // (BinaryReader.ReadBytes silently returns fewer bytes than requested at the end of the stream.)

    private static byte[] Truncate(byte[] bytes, int count = 2) => bytes[..^count];

    [Fact]
    public void TruncatedIntArray() =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<int[]>(Truncate(BonSerializer.Serialize(IntArray))));

    [Fact]
    public void TruncatedByteArray() =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<byte[]>(Truncate(BonSerializer.Serialize(ByteArray))));

    [Fact]
    public void TruncatedByteArrayWithOneMissingByte() =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<byte[]>(Truncate(BonSerializer.Serialize(ByteArray), 1)));

    // The member is read by the source generated reader.

    [Fact]
    public void TruncatedWithByteArray() =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<WithByteArray>(Truncate(BonSerializer.Serialize(new WithByteArray(ByteArray)))));

    [Fact]
    public void TruncatedWithNullableByteArray() =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<WithNullableByteArray>(Truncate(BonSerializer.Serialize(new WithNullableByteArray(ByteArray)))));

    // A Guid is serialized as a byte array.

    [Fact]
    public void TruncatedGuid() =>
        Assert.Throws<EndOfStreamException>(() => BonSerializer.Deserialize<Guid>(Truncate(BonSerializer.Serialize(Guid.NewGuid()))));
}
