using System.Globalization;

namespace Bon.SourceGeneration.Test;

/// <summary>
/// Checks that the generated code compiles for types that are easy to get wrong.
/// </summary>
public sealed class GeneratedCodeTest : DiagnosticTestBase
{
    /// <summary>
    /// Otherwise a project that generates a documentation file gets warnings that the user cannot fix.
    /// </summary>
    [Fact]
    public void PublicMembersHaveXmlComments()
    {
        var result = RequireSuccess("[BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } }");

        Assert.Empty(result.Warnings);
    }

    /// <summary>
    /// Otherwise a project that treats warnings as errors cannot mark a serialized member as obsolete.
    /// </summary>
    [Fact]
    public void ObsoleteTypesAndMembersGiveNoWarnings()
    {
        var result = RequireSuccess("""
            [BonObject] public sealed class A
            {
                [BonMember(1), Obsolete] public int X { get; set; }
                [BonMember(2), Obsolete("Use X")] public int Y { get; set; }
                [BonMember(3)] public B? Z { get; set; }
                [BonMember(4)] public E E { get; set; }
            }
            [BonObject, Obsolete("Use A")] public sealed record B([property: BonMember(1), Obsolete] int X);
            [Obsolete] public enum E { X }
            """);

        Assert.Empty(result.Warnings);
    }

    /// <summary>
    /// The generated code needs accessors to set these members, which have to repeat the generic type parameters.
    /// </summary>
    [Fact]
    public void InitAndRequiredMembersCompile()
    {
        var result = RequireSuccess("""
            [BonObject] public sealed class A<@class, T> where @class : class?, new() where T : struct, IComparable<T>
            {
                [BonMember(1)] public required @class X { get; init; }
                [BonMember(2)] public T? Y { get; init; }
                [BonMember(3)] public List<(T, @class)>? @event { get; init; }
            }
            [BonObject] public sealed class C<Invoke> { [BonMember(1)] public required Invoke X { get; init; } }
            [BonObject] public struct S { [BonMember(1)] public required int X { get; init; } }
            [BonObject] public sealed class S2 { [BonMember(1)] public int X { get; init; } }
            [BonObject] public sealed class B
            {
                [BonMember(1)] public A<S2, int>? X { get; init; }
                [BonMember(2)] public A<List<int>, long>? Y { get; init; }
                [BonMember(3)] public S Z { get; init; }
                [BonMember(4)] public Used? Used { get; init; }
                [BonMember(5)] public C<int>? V { get; init; }
            }
            """, """
            [BonObject] public sealed class Used { [BonMember(1)] public required int X { get; init; } }
            """);

        Assert.Empty(result.Warnings);
    }

    /// <summary>
    /// The generated code has a class Accessor1 with a method InvokeAccessor.
    /// </summary>
    [Theory]
    [InlineData("Accessor1")]
    [InlineData("InvokeAccessor")]
    public void TypeParameterNamedAfterAccessor(string name) => RequireSuccess($$"""
        [BonObject] public sealed class A<{{name}}> { [BonMember(1)] public {{name}}? X { get; init; } }
        [BonObject] public sealed class B { [BonMember(1)] public A<int>? X { get; set; } }
        """);

    [Theory]
    [InlineData("int[][]")]
    [InlineData("int[]?[]?[]")]
    [InlineData("byte[][]")]
    [InlineData("int?[][]")]
    [InlineData("List<int[]>[]")]
    [InlineData("List<int>[][]")]
    [InlineData("(int, string)[][]")]
    [InlineData("Dictionary<string, int[][]>")]
    [InlineData("IReadOnlyList<int[][]>")]
    [InlineData("HashSet<int[]>[]")]
    [InlineData("ISet<string?>")]
    [InlineData("IReadOnlySet<int?>")]
    public void JaggedArray(string type) =>
        RequireSuccess($$"""[BonObject] public sealed class A { [BonMember(1)] public {{type}} X { get; set; } = null!; }""");

    [Fact]
    public void MultidimensionalArrayIsRejected() => RequireError(
        8468,
        "[BonObject] public sealed class A { [BonMember(1)] public int[,] X { get; set; } = null!; }",
        "int[*,*]");

    /// <summary>
    /// The generated code copies these collections to an array, and must not use an extension method of the user for that.
    /// </summary>
    [Theory]
    [InlineData("IEnumerable<string>")]
    [InlineData("ICollection<string>")]
    [InlineData("IReadOnlyCollection<string>")]
    public void UserHasToArrayExtensionMethod(string type) => RequireSuccess($$"""
        [BonObject] public sealed class A { [BonMember(1)] public {{type}}? X { get; set; } }
        internal static class Extensions { public static int ToArray<T>(this IEnumerable<T> values) => 1; }
        """);

    [Fact]
    public void MembersNamedAfterKeywords() => RequireSuccess("""
        [BonObject] public sealed class A { [BonMember(1)] public int @class { get; set; } [BonMember(2)] public int @int; }
        [BonObject] public sealed record B([property: BonMember(1)] int @event);
        [BonObject] public sealed class @struct { [BonMember(1)] public @struct? X { get; set; } }
        """);

    [Fact]
    public void GenericTypeNamedAfterKeyword() => RequireSuccess("""
        [BonObject] public sealed class @class<T> { [BonMember(1)] public T X { get; set; } = default!; }
        [BonObject] public sealed class A { [BonMember(1)] public @class<int>? X { get; set; } }
        """);

    [Fact]
    public void GenericTypeInsideOtherType() => RequireSuccess("""
        public static class Outer { [BonObject] public sealed class Inner<T> { [BonMember(1)] public T X { get; set; } = default!; } }
        [BonObject] public sealed class A { [BonMember(1)] public Outer.Inner<int>? X { get; set; } }
        """);

    [Fact]
    public void TypeInsideGenericType() => RequireSuccess("""
        public static class Outer<T>
        {
            [BonObject] public sealed class Inner { [BonMember(1)] public T X { get; set; } = default!; }
            [BonObject] public sealed class Inner<T2> { [BonMember(1)] public T X { get; set; } = default!; [BonMember(2)] public T2 Y { get; set; } = default!; }
        }
        [BonObject] public sealed class A
        {
            [BonMember(1)] public Outer<int>.Inner? X { get; set; }
            [BonMember(2)] public Outer<string>.Inner? Y { get; set; }
            [BonMember(3)] public Outer<string>.Inner<int>? Z { get; set; }
        }
        """);

    [Fact]
    public void EnumInsideGenericType() => RequireSuccess("""
        public static class Outer<T> { public enum E { X } }
        [BonObject] public sealed class A { [BonMember(1)] public Outer<int>.E X { get; set; } }
        """);

    [Fact]
    public void ReadOnlyFieldWithoutConstructorIsRejected() => RequireError(
        6172,
        "[BonObject] public sealed class A { [BonMember(1)] public readonly int X; }",
        "Member 'X' of class 'TestNamespace.A' does not have an accessible setter.");

    [Fact]
    public void ReadOnlyFieldWithConstructor() => RequireSuccess(
        "[BonObject] public sealed class A(int x) { [BonMember(1)] public readonly int X = x; }");

    [Fact]
    public void RequiredMembersWithConstructor()
    {
        var result = RequireSuccess("""
            [BonObject]
            public sealed class A(int y, int x)
            {
                [BonMember(1)] public required int X { get; init; } = x;
                [BonMember(2)] public int Y { get; } = y;
            }
            """);

        Assert.Contains("(arg0, arg1) { X = arg1 };", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void InheritedRequiredFieldWithConstructor() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public required int @class; }
        [BonObject] public sealed class A : Base { public A(int @class) => this.@class = @class; }
        """);

    [Fact]
    public void RequiredMemberWithConstructorThatSetsIt()
    {
        var result = RequireSuccess("""
            [BonObject]
            [method: System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
            public sealed class A(int x) { [BonMember(1)] public required int X { get; init; } = x; }
            """);

        Assert.Contains("(arg0);", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void PublicTypeInsidePrivateTypeIsRejected() => RequireError(
        1124,
        "public class Outer { private class Middle { [BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } } } }",
        "should be public or internal");

    [Fact]
    public void EnumInsidePrivateTypeIsRejected() => RequireError(
        1124,
        "public class Outer { private class Middle { [BonObject] public enum E { X } } }",
        "Type 'TestNamespace.Outer.Middle.E' should be public or internal.");

    [Fact]
    public void PrivateInterfaceIsRejected() => RequireError(
        1124,
        """
        public class Outer
        {
            [BonObject] [BonDerivedType(1, typeof(A))] private interface I { }
            [BonObject] public sealed class A : I { [BonMember(1)] public int X { get; set; } }
        }
        """,
        "Type 'TestNamespace.Outer.I' should be public or internal.");

    [Fact]
    public void GenericOnDeserializedIsNotCalled() => RequireSuccess(
        "[BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } public void OnDeserialized<T>() { } }");

    /// <summary>
    /// The check costs time, so it should only be generated for types that need it.
    /// </summary>
    [Theory]
    [InlineData("int", false)]
    [InlineData("B", false)]
    [InlineData("A?", true)]
    [InlineData("List<(int, A?)>", true)]
    [InlineData("Dictionary<int, C>", true)]
    [InlineData("I", true)]
    public void StackIsOnlyCheckedForRecursiveTypes(string type, bool expected)
    {
        var result = RequireSuccess($$"""
            [BonObject] public sealed class A { [BonMember(1)] public {{type}} X { get; set; } = default!; }
            [BonObject] public sealed class B { [BonMember(1)] public int X { get; set; } }
            {{(type == "Dictionary<int, C>" ? "[BonObject] public sealed class C { [BonMember(1)] public A? X { get; set; } }" : "")}}
            {{(type == "I" ? "[BonObject] [BonDerivedType(1, typeof(A))] public interface I { }" : "")}}
            """.Replace("class A {", type == "I" ? "class A : I {" : "class A {"));

        Assert.Equal(expected, result.GeneratedSources["TestNamespace.Context.g.cs"].Contains("EnsureSufficientStack"));
    }

    [Fact]
    public void StructsImplementingInterface() => RequireSuccess("""
        [BonObject] [BonDerivedType(1, typeof(A))] [BonDerivedType(2, typeof(B))] public interface I { }
        [BonObject] public struct A : I { [BonMember(1)] public int X { get; set; } }
        [BonObject] public struct B : I { [BonMember(1)] public I? X { get; set; } }
        """);

    [Theory]
    [InlineData("Schema")]
    [InlineData("Type")]
    [InlineData("Action")]
    [InlineData("List")]
    [InlineData("Delegate")]
    [InlineData("SchemaType")]
    [InlineData("BonInput")]
    [InlineData("Read")]
    [InlineData("NativeSerializer")]
    [InlineData("System")]
    [InlineData("Bon")]
    [InlineData("TestNamespace")]
    public void TypeWithNameThatTheGeneratedCodeUses(string name) => RequireSuccess(
        $$"""[BonObject] public sealed class {{name}} { [BonMember(1)] public int X { get; set; } }""");

    /// <summary>
    /// The operators make the expression key == null ambiguous.
    /// </summary>
    [Fact]
    public void DictionaryKeyWithEqualityOperators() => RequireSuccess("""
        #pragma warning disable CS0660, CS0661
        [BonObject] public sealed class Key
        {
            [BonMember(1)] public int X { get; set; }
            public static bool operator ==(Key? a, Key? b) => ReferenceEquals(a, b);
            public static bool operator !=(Key? a, Key? b) => !(a == b);
            public static bool operator ==(Key? a, string? b) => false;
            public static bool operator !=(Key? a, string? b) => true;
        }
        [BonObject] public sealed class A { [BonMember(1)] public Dictionary<Key, int>? X { get; set; } }
        """);

    /// <summary>
    /// Inside the namespace the class hides the namespace with the same name.
    /// </summary>
    [Theory]
    [InlineData("TestNamespace")]
    [InlineData("System")]
    public void AllKindsOfTypesNextToTypeWithNameOfNamespace(string name) => RequireSuccess($$"""
        [BonObject] public sealed class {{name}} { [BonMember(1)] public int X { get; set; } }
        [BonObject] public enum E { X }
        [BonObject] [BonDerivedType(1, typeof(S))] [BonDerivedType(2, typeof(C))] public interface I { }
        [BonObject] public struct S : I { [BonMember(1)] public int X { get; set; } }
        [BonObject] public sealed record C([property: BonMember(1)] Guid X, [property: BonMember(2)] DateTime? Y) : I;
        [BonObject] public sealed class G<T> { [BonMember(1)] public T X { get; set; } = default!; public enum Inner { X } }
        [BonObject] public sealed class A
        {
            [BonMember(1)] public {{name}}? M1 { get; set; }
            [BonMember(2)] public {{name}}[]? M2 { get; set; }
            [BonMember(3)] public Dictionary<Guid, List<{{name}}?>>? M3 { get; set; }
            [BonMember(4)] public ({{name}} A, TimeSpan? B)? M4 { get; set; }
            [BonMember(5)] public G<{{name}}>? M5 { get; set; }
            [BonMember(6)] public G<int>.Inner? M6 { get; set; }
            [BonMember(7)] public E? M7 { get; set; }
            [BonMember(8)] public S? M8 { get; set; }
            [BonMember(9)] public I? M9 { get; set; }
            [BonMember(10)] public IEnumerable<DateOnly>? M10 { get; set; }
        }
        """);

    /// <summary>
    /// The minus sign of for example Swedish is not valid in C#.
    /// </summary>
    [Fact]
    public void CultureHasNoEffectOnTheGeneratedCode()
    {
        const string code = """
            [BonObject] public sealed record A([property: BonMember(1)] int X = -1, [property: BonMember(2)] double Y = -1.5);
            """;
        var expected = RequireSuccess(code).GeneratedSources["TestNamespace.Context.g.cs"];
        var originalCulture = CultureInfo.CurrentCulture;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "\u2212";
        culture.NumberFormat.NumberDecimalSeparator = ",";

        try
        {
            CultureInfo.CurrentCulture = culture;

            Assert.Equal(expected, RequireSuccess(code).GeneratedSources["TestNamespace.Context.g.cs"]);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
