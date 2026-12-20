namespace Bon.Serializer.Test.BonSerialization;

public sealed class OnDeserializedTest : BonSerializerTestBase
{
    // OnDeserialized should be called exactly once, whether the data was written with the same schema (fast path)
    // or with a different schema (slow path, which uses the reader factories).

    [Fact]
    public void ClassSameSchema()
    {
        var result = Serialize(new ClassWithOnDeserialized { Int1 = 1, Int2 = 2 }).DeserializeFast<ClassWithOnDeserialized>()!;

        Assert.Equal(1, result.OnDeserializedCalls);
    }

    [Fact]
    public void ClassDifferentSchema()
    {
        var result = Serialize(Dog).DeserializeSlow<ClassWithOnDeserialized>()!;

        Assert.Equal(Age, result.Int1);
        Assert.Equal(1, result.OnDeserializedCalls);
    }

    [Fact]
    public void StructSameSchema()
    {
        var result = Serialize(new StructWithOnDeserialized { Int1 = 1, Int2 = 2 }).DeserializeFast<StructWithOnDeserialized>();

        Assert.Equal(1, result.OnDeserializedCalls);
    }

    [Fact]
    public void StructDifferentSchema()
    {
        var result = Serialize(Dog).DeserializeSlow<StructWithOnDeserialized>();

        Assert.Equal(Age, result.Int1);
        Assert.Equal(1, result.OnDeserializedCalls);
    }

    [Fact]
    public void NullableStructDifferentSchema()
    {
        var result = Serialize(Dog).DeserializeSlow<StructWithOnDeserialized?>();

        Assert.Equal(Age, result!.Value.Int1);
        Assert.Equal(1, result.Value.OnDeserializedCalls);
    }
}
