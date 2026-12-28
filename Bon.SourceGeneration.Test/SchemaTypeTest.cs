namespace Bon.SourceGeneration.Test;

public sealed class SchemaTypeTest
{
    /// <summary>
    /// The generated code contains the numbers of the enum of the source generator, and the serializer reads them as its own enum.
    /// </summary>
    [Fact]
    public void EnumsOfSourceGeneratorAndSerializerAreIdentical() => Assert.Equal(
        Enum.GetValues<Serializer.Schemas.SchemaType>().Select(value => (value.ToString(), (int)value)),
        Enum.GetValues<SchemaType>().Select(value => (value.ToString(), (int)value)));
}
