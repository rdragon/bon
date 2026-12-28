using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bon.Serializer.Test.BonSerialization;

public sealed class BonToJsonDeserializerTest : BonSerializerTestBase
{
    [Fact] public void TestString() => Run(String);
    [Fact] public void TestBool() => Run(Bool, "1");
    [Fact] public void TestByte() => Run(Byte);
    [Fact] public void TestSByte() => Run(SByte);
    [Fact] public void TestShort() => Run(Short);
    [Fact] public void TestUShort() => Run(UShort);
    [Fact] public void TestInt() => Run(Int);
    [Fact] public void TestUInt() => Run(UInt);
    [Fact] public void TestLong() => Run(Long);
    [Fact] public void TestULong() => Run(ULong);
    [Fact] public void TestFloat() => Run(Float);
    [Fact] public void TestDouble() => Run(Double);
    [Fact] public void TestDecimal() => Run(Decimal);

    // A char is written as its character code, because a JSON string cannot represent half of a surrogate pair.
    [Fact] public void TestChar() => Run('A', "65");
    [Fact] public void TestSurrogate() => Run('\uD83D', "55357");
    [Fact] public void TestNullableChar() => Run((char?)'A', "65");
    [Fact] public void TestDefaultWithNullableChar() => Run(DefaultWithNullableChar, "[null]");

    // A DateOnly is written as its day number.
    [Fact] public void TestDateOnly() => Run(DateOnly.FromDayNumber(738996), "738996");
    [Fact] public void TestMaxDateOnly() => Run(DateOnly.MaxValue, "3652058");
    [Fact] public void TestNullableDateOnly() => Run((DateOnly?)DateOnly.FromDayNumber(738996), "738996");
    [Fact] public void TestGuid() => Run(new Guid("01020304-0506-0708-090a-0b0c0d0e0fff"), "\"01020304-0506-0708-090a-0b0c0d0e0fff\"");
    [Fact] public void TestDefaultWithNullableGuid() => Run(DefaultWithNullableGuid, "[null]");

    [Fact] public void TestDefaultWithNullableDateOnly() => Run(DefaultWithNullableDateOnly, "[null]");

    // JSON numbers cannot represent NaN or infinity, so these are written as strings.
    [Fact] public void TestDoubleNaN() => Run(double.NaN, "\"NaN\"");
    [Fact] public void TestDoublePositiveInfinity() => Run(double.PositiveInfinity, "\"Infinity\"");
    [Fact] public void TestDoubleNegativeInfinity() => Run(double.NegativeInfinity, "\"-Infinity\"");
    [Fact] public void TestFloatNaN() => Run(float.NaN, "\"NaN\"");
    [Fact] public void TestFloatPositiveInfinity() => Run(float.PositiveInfinity, "\"Infinity\"");
    [Fact] public void TestNullableDoubleNaN() => Run((double?)double.NaN, "\"NaN\"");
    [Fact] public void TestNullableDoubleNegativeInfinity() => Run((double?)double.NegativeInfinity, "\"-Infinity\"");
    [Fact] public void TestNullableFloatNaN() => Run((float?)float.NaN, "\"NaN\"");

    [Fact] public void TestNullableString() => Run(NullableString);
    [Fact] public void TestNullableBool() => Run(NullableBool, "1");
    [Fact] public void TestNullableByte() => Run(NullableByte);
    [Fact] public void TestNullableSByte() => Run(NullableSByte);
    [Fact] public void TestNullableShort() => Run(NullableShort);
    [Fact] public void TestNullableUShort() => Run(NullableUShort);
    [Fact] public void TestNullableInt() => Run(NullableInt);
    [Fact] public void TestNullableUInt() => Run(NullableUInt);
    [Fact] public void TestNullableLong() => Run(NullableLong);
    [Fact] public void TestNullableULong() => Run(NullableULong);
    [Fact] public void TestNullableFloat() => Run(NullableFloat, JsonSerializer.Serialize((double?)NullableFloat));
    [Fact] public void TestNullableDouble() => Run(NullableDouble);
    [Fact] public void TestNullableDecimal() => Run(NullableDecimal);

    private static string DogJson => $"[{Age}]";
    private static string OtherDogJson => $"[{OtherAge}]";
    private static string IAnimalJson => $"[{DogId},{DogJson}]";

    [Fact] public void TestDog() => Run(Dog, DogJson);
    [Fact] public void TestWithNullableDog() => Run(WithNullableDog, $"[{DogJson}]");
    [Fact] public void TestDefaultWithNullableDog() => Run(DefaultWithNullableDog, "[null]");
    [Fact] public void TestTwoInts() => Run(TwoInts, $"[{Int1},{Int2}]");

    [Fact] public void TestIAnimal() => Run(IAnimal, IAnimalJson);
    [Fact] public void TestDefaultWithNullableIAnimal() => Run(DefaultWithNullableIAnimal, "[null]");

    [Fact] public void TestTuple2() => Run(Tuple2, $"[{DogJson},{Int}]");
    [Fact] public void TestWithNullableTuple2() => Run(WithNullableTuple2, $"[[{DogJson},{Int}]]");
    [Fact] public void TestDefaultWithNullableTuple2() => Run(DefaultWithNullableTuple2, "[null]");

    [Fact] public void TestTuple3() => Run(Tuple3, $"[{DogJson},{Int},{IAnimalJson}]");
    [Fact] public void TestWithNullableTuple3() => Run(WithNullableTuple3, $"[[{DogJson},{Int},{IAnimalJson}]]");
    [Fact] public void TestDefaultWithNullableTuple3() => Run(DefaultWithNullableTuple3, "[null]");

    [Fact] public void TestArray() => Run(Array, $"[{DogJson},{OtherDogJson}]");
    [Fact] public void TestDefaultWithNullableArray() => Run(DefaultWithNullableArray, "[null]");

    [Fact] public void TestDictionary() => Run(Dictionary, $"[[{Int},{DogJson}]]");

    [Theory]
    [InlineData("{\"SchemaType\":\"Record\"}")]
    [InlineData("{\"SchemaType\":\"Record\",\"LayoutId\":0}")]
    [InlineData("{\"SchemaType\":\"Record\",\"LayoutId\":-3}")]
    [InlineData("{\"SchemaType\":\"Record\",\"LayoutId\":9999}")]
    public void TestJsonToBonWithInvalidLayoutId(string schemaJson)
    {
        var json = $"{{\"schema\":{schemaJson},\"body\":[]}}";

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(json));
        Assert.StartsWith("No layout with ID", exception.Message);
    }

    [Fact]
    public void SchemaArgumentsOfNativeSchemaAreIgnored()
    {
        var json = "{\"schema\":{\"SchemaType\":\"Int\",\"SchemaArguments\":[{\"SchemaType\":\"Int\"}]},\"body\":5}";

        Assert.Equal([(byte)SchemaType.Int, 5, 0, 0, 0], BonSerializer.JsonToBon(json));
    }

    [Fact]
    public void BytesAfterTheMessageAreRejected()
    {
        var bytes = BonSerializer.Serialize(5);

        var exception = Assert.Throws<DeserializationFailedException>(() => BonSerializer.BonToJson([.. bytes, 1, 2]));

        Assert.Equal("2 bytes were not read.", exception.Message);
    }

    [Fact]
    public void StreamCanContainMultipleMessages()
    {
        var stream = new MemoryStream([.. BonSerializer.Serialize(5), .. BonSerializer.Serialize("a")]);

        Assert.Equal("5", BonSerializer.BonToJson(stream)["body"]!.ToJsonString());
        Assert.Equal("\"a\"", BonSerializer.BonToJson(stream)["body"]!.ToJsonString());
        Assert.Equal(stream.Length, stream.Position);
    }

    [Theory]
    [InlineData("{\"SchemaType\":\"Array\"}", "Expected 1 schema arguments for Array but found 0.")]
    [InlineData("{\"SchemaType\":\"Array\",\"SchemaArguments\":[{\"SchemaType\":\"Int\"},{\"SchemaType\":\"Int\"}]}", "Expected 1 schema arguments for Array but found 2.")]
    [InlineData("{\"SchemaType\":\"NullableTuple2\",\"SchemaArguments\":[{\"SchemaType\":\"Int\"}]}", "Expected 2 schema arguments for NullableTuple2 but found 1.")]
    public void InvalidSchemaArgumentsAreRejected(string schemaJson, string expectedMessage)
    {
        var json = $"{{\"schema\":{schemaJson},\"body\":[]}}";

        var exception = Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(json));

        Assert.Equal(expectedMessage, exception.Message);
    }

    [Fact]
    public void SchemaWithMaximumDepth()
    {
        const int Depth = 100;
        var bytes = Enumerable.Repeat((byte)SchemaType.Array, Depth - 1).Append((byte)SchemaType.Int).Append((byte)0).ToArray();

        var json = BonSerializer.BonToJson(bytes);

        Assert.Equal(bytes, BonSerializer.JsonToBon(json));

        var tooDeep = json.Replace("{\"SchemaType\":\"Int\"}", "{\"SchemaType\":\"Array\",\"SchemaArguments\":[{\"SchemaType\":\"Int\"}]}");
        Assert.Throws<InvalidOperationException>(() => BonSerializer.JsonToBon(tooDeep));
    }

    private void Run<T>(T value)
    {
        var expectedJson = JsonSerializer.Serialize(value);

        Run(value, expectedJson);
    }

    private void Run<T>(T value, string expectedBodyJson)
    {
        var json = DeserializeToJson(value);
        var actualBodyJson = GetBodyJson(json);
        Assert.Equal(expectedBodyJson, actualBodyJson);

        var actualValue = SerializeFromJson<T>(json);
        Assert.Equal(value, actualValue);
    }

    private string DeserializeToJson<T>(T value) => Serialize(value).DeserializeToJson();

    private static string GetBodyJson(string json) => JsonNode.Parse(json)!.AsObject().GetPropertyValue("body").ToJsonString();

    private T? SerializeFromJson<T>(string json)
    {
        var bytes = BonSerializer.JsonToBon(json);

        return BonSerializer.Deserialize<T>(bytes);
    }
}
