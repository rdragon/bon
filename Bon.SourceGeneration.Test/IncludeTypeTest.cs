namespace Bon.SourceGeneration.Test;

/// <summary>
/// Tests the BonIncludeType attribute on the context class.
/// </summary>
public sealed class IncludeTypeTest
{
    private const string Library = """
        [BonObject] public sealed class Outer { [BonMember(1)] public Inner? Inner { get; set; } }
        [BonObject] public sealed class Inner { [BonMember(1)] public int X { get; set; } }
        [BonObject] public sealed class Unused { [BonMember(1)] public int Y { get; set; } }
        [BonObject] public struct Struct { [BonMember(1)] public int Z { get; set; } }
        [BonDerivedType(1, typeof(Circle))] public interface IShape;
        [BonObject] public sealed class Circle : IShape { [BonMember(1)] public int Radius { get; set; } }
        public enum Color { Red }
        [BonObject] public sealed class Node<T> { [BonMember(1)] public T? Value { get; set; } }
        public sealed class NoBonObject { }
        """;

    [Theory]
    [InlineData("Outer", "TestNamespace.Outer")]
    [InlineData("Outer", "TestNamespace.Inner")]
    [InlineData("Struct", "TestNamespace.Struct")]
    [InlineData("Struct?", "TestNamespace.Struct")]
    [InlineData("IShape", "TestNamespace.Circle")]
    [InlineData("Color", "TestNamespace.Color")]
    [InlineData("Node<long>", "TestNamespace.Node<long>")]
    [InlineData("List<Inner>", "TestNamespace.Inner")]
    [InlineData("KeyValuePair<int, Inner>", "TestNamespace.Inner")]
    [InlineData("KeyValuePair<int, Inner>?", "TestNamespace.Inner")]
    public void TypeOfOtherProjectIsIncluded(string type, string expected)
    {
        var code = GetCode(RequireSuccess(GetContext(type), Library));

        Assert.Contains(expected, code);
        Assert.DoesNotContain("TestNamespace.Unused", code);
    }

    [Fact]
    public void MultipleTypesAreIncluded()
    {
        var code = GetCode(RequireSuccess(GetContext("Inner", "Circle"), Library));

        Assert.Contains("TestNamespace.Inner", code);
        Assert.Contains("TestNamespace.Circle", code);
    }

    [Fact]
    public void TypeThatIsAlreadyFoundIsNotGeneratedTwice()
    {
        const string A = "[BonObject] public struct A { [BonMember(1)] public int X { get; set; } } ";

        var expected = GetCode(RequireSuccess(A + GetContext()));

        Assert.Equal(expected, GetCode(RequireSuccess(A + GetContext("A", "A?", "A"))));
    }

    [Fact]
    public void ClosedGenericTypeOfSameProjectIsIncluded()
    {
        const string Node = "[BonObject] public sealed class Node<T> { [BonMember(1)] public T? Value { get; set; } } ";

        Assert.DoesNotContain("Node<long>", GetCode(RequireSuccess(Node + GetContext())));
        Assert.Contains("Node<long>", GetCode(RequireSuccess(Node + GetContext("Node<long>"))));
    }

    [Theory]
    [InlineData("Node<>")]
    [InlineData("Node<>.Nested")]
    public void OpenGenericTypeIsRejected(string type)
    {
        const string Node = "[BonObject] public class Node<T> { [BonObject] public class Nested { } } ";

        var diagnostic = Assert.Single(GeneratorRunner.Run(Node + GetContext(type)).Diagnostics);

        Assert.Equal("BON7305", diagnostic.Id);
        Assert.Contains("must have type arguments", diagnostic.GetMessage());
        Assert.NotNull(diagnostic.Location.SourceTree);
    }

    [Theory]
    [InlineData("NoBonObject", false)]
    [InlineData("NoBonObject", true)]
    [InlineData("LocalNode<NoBonObject>", false)]
    [InlineData("LocalNode<NoBonObject>", true)]
    public void TypeWithoutBonObjectIsRejected(string type, bool inIde)
    {
        const string Node = "[BonObject] public sealed class LocalNode<T> { [BonMember(1)] public T? Value { get; set; } } ";

        var diagnostic = Assert.Single(GeneratorRunner.Run(Node + GetContext(type), Library, inIde: inIde).Diagnostics);

        Assert.Equal("BON1761", diagnostic.Id);
        Assert.Equal("Context", diagnostic.Location.SourceTree?.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Fact]
    public void AddingTheAttributeUpdatesTheGeneratedCode()
    {
        const string Node = "[BonObject] public sealed class Node<T> { [BonMember(1)] public T? Value { get; set; } } ";

        var actual = GeneratorRunner.RunAfterEdit(Node + GetContext("Node<int>"), Node + GetContext("Node<long>"));

        Assert.Equal(GetCode(RequireSuccess(Node + GetContext("Node<long>"))), actual);
    }

    private static string GetContext(params string[] types) =>
        "[BonSerializerContext] " +
        string.Concat(types.Select(type => $"[BonIncludeType(typeof({type}))] ")) +
        "public partial class Context : IBonSerializerContext { }";

    private static string GetCode(GeneratorResult result) => result.GeneratedSources["TestNamespace.Context.g.cs"];

    private static GeneratorResult RequireSuccess(string code, string? libraryCode = null)
    {
        var result = GeneratorRunner.Run(code, libraryCode);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.CompilationErrors);

        return result;
    }
}
