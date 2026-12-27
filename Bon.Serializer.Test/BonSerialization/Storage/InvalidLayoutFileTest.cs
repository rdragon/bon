namespace Bon.Serializer.Test.BonSerialization.Storage;

public class InvalidLayoutFileTest : BonSerializerTestBase
{
    private const byte Timestamp = 255;
    private const byte LayoutId = 1;
    private const byte MemberCount = 1;

    [Fact]
    public void LayoutIdOutOfRange() => Run([
        Timestamp,
        0], "Layout ID out of range");

    [Fact]
    public void MemberCountOutOfRange() => Run([
        Timestamp,
        LayoutId,
        .. GetCompactIntBytes(10_001)], "Member count out of range");

    [Fact]
    public void MemberIdOutOfRange() => Run([
        Timestamp,
        LayoutId,
        MemberCount,
        .. GetCompactIntBytes(-1)], "Member ID out of range");

    [Fact]
    public void UnexpectedLayoutId() => Run([
        Timestamp,
        2,
        MemberCount], "Unexpected layout ID");

    [Fact]
    public void UnknownLayoutId() => Run([
        Timestamp,
        LayoutId,
        MemberCount,
        1, // Member ID
        (byte)SchemaType.NullableRecord,
        99], "Unknown layout ID 99");

    private static void Run(byte[] bytes, string expectedSubstring)
    {
        var layoutFile = new FakeLayoutFile { Bytes = bytes };
        var exception = Assert.ThrowsAny<Exception>(() => BonSerializer.CreateAsync(new TestBonSerializerContext(), layoutFile).Result);
        var inner = Assert.IsType<DeserializationFailedException>(exception.InnerException ?? exception);
        Assert.Contains(expectedSubstring, inner.Message);
    }
}
