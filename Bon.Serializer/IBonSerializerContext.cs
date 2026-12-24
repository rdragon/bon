namespace Bon.Serializer;

public interface IBonSerializerContext
{
    /// <summary>
    /// The code that the source generator has generated for this class. The serializer uses this property.
    /// </summary>
    ISourceGenerationContext SourceGenerationContext =>
        throw new InvalidOperationException(
            $"The source generator did not find the class {GetType()}. " +
            $"Perhaps this class is missing the BonSerializerContext attribute?");
}
