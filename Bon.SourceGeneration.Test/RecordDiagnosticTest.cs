using Microsoft.CodeAnalysis;

namespace Bon.SourceGeneration.Test;

public sealed class RecordDiagnosticTest : DiagnosticTestBase
{
    [Fact]
    public void ValidRecordsGenerateCode()
    {
        var result = RequireSuccess("""
            [BonObject] public sealed record class Person([property: BonMember(1)] string Name, [property: BonMember(2)] int Age);
            """);

        Assert.Contains("Person", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    // BON6358

    /// <summary>
    /// Without a limit on the number of types the generator would end with a stack overflow, or use all memory if T is used multiple times.
    /// </summary>
    [Theory]
    [InlineData("Node<T[]>")]
    [InlineData("Node<List<T>>")]
    [InlineData("Node<(T, T)>")]
    [InlineData("Node<(T, T, T)>")]
    [InlineData("Node<Dictionary<T, Dictionary<T, T>>>")]
    [InlineData("Node<Node<T>>")]
    [InlineData("Dictionary<int, Node<T?[]>[]>")]
    [InlineData("Node<T[]>.Inner")]
    public void InfiniteNumberOfTypesIsRejected(string type) => RequireError(6358, $$"""
        [BonObject] public sealed class Node<T>
        {
            [BonMember(1)] public {{type}}? X { get; set; }
            [BonObject] public sealed class Inner { [BonMember(1)] public {{type}}? X { get; set; } }
        }
        [BonObject] public sealed class A { [BonMember(1)] public Node<int>? X { get; set; } }
        """, "Node<T>");

    /// <summary>
    /// The error moves up through all the types to the code that uses the library.
    /// </summary>
    [Theory]
    [InlineData("Node<T[]>")]
    [InlineData("Node<(T, T, T)>")]
    public void InfiniteNumberOfTypesInLibraryIsRejected(string type) => RequireError(
        6358,
        "[BonObject] public sealed class A { [BonMember(1)] public Node<int>? X { get; set; } }",
        "Node<T>",
        $$"""[BonObject] public sealed class Node<T> { [BonMember(1)] public {{type}}? X { get; set; } }""");

    /// <summary>
    /// The number of type arguments only grows once per cycle, so the types stay small for a long time.
    /// Without a limit on the depth the generator would end with a stack overflow.
    /// </summary>
    [Theory]
    [InlineData(3)]
    [InlineData(50)]
    [InlineData(250)]
    public void InfiniteNumberOfTypesViaCycleIsRejected(int count)
    {
        var classes = Enumerable.Range(1, count).Select(i =>
            $"[BonObject] public sealed class C{i}<T> {{ [BonMember(1)] public {(i < count ? $"C{i + 1}<T>" : "C1<T[]>")}? X {{ get; set; }} }}");

        RequireError(6358, $$"""
            {{string.Join("\n", classes)}}
            [BonObject] public sealed class A { [BonMember(1)] public C1<int>? X { get; set; } }
            """, "leads to too many types");
    }

    /// <summary>
    /// The first member resets one of the type arguments, so the types grow much slower than the depth.
    /// </summary>
    [Fact]
    public void InfiniteNumberOfTypesThatGrowSlowlyIsRejected() => RequireError(6358, """
        [BonObject] public sealed class Node<T, U>
        {
            [BonMember(1)] public Node<int, T>? X { get; set; }
            [BonMember(2)] public Node<T[], U>? Y { get; set; }
        }
        [BonObject] public sealed class A { [BonMember(1)] public Node<int, int>? X { get; set; } }
        """, "Node<T, U>");

    /// <summary>
    /// The depth is only limited for types that refer to each other, not for the total number of types.
    /// </summary>
    [Fact]
    public void ManyGenericTypesAreAccepted() => RequireSuccess($$"""
        [BonObject] public sealed class Node<T> { [BonMember(1)] public T? X { get; set; } }
        {{string.Join("\n", Enumerable.Range(1, 300).Select(i =>
            $"[BonObject] public sealed class C{i} {{ [BonMember(1)] public int X {{ get; set; }} }}"))}}
        [BonObject] public sealed class A
        {
            {{string.Join("\n", Enumerable.Range(1, 300).Select(i => $"[BonMember({i})] public Node<C{i}>? X{i} {{ get; set; }}"))}}
        }
        """);

    [Fact]
    public void GenericTypeWithMemberWithOtherTypeArguments() => RequireSuccess("""
        [BonObject] public sealed class Node<T, U> { [BonMember(1)] public Node<U, T>? X { get; set; } [BonMember(2)] public Node<int, int>? Y { get; set; } }
        [BonObject] public sealed class A { [BonMember(1)] public Node<List<int[]>, (string, long)>? X { get; set; } }
        """);

    [Theory]
    [InlineData("Uri?")]
    [InlineData("List<(int, Uri)>?")]
    public void ErrorInTypeWithoutSourceCodeIsReportedAtTheMember(string type)
    {
        var code = $"[BonObject] public sealed class A {{ [BonMember(1)] public {type} Value {{ get; set; }} }}";

        var diagnostic = RequireError(1761, code, "Type 'System.Uri' must have a BonObjectAttribute.");

        Assert.Equal("Value", diagnostic.Location.SourceTree!.ToString().Substring(diagnostic.Location.SourceSpan.Start, 5));
    }

    /// <summary>
    /// The member of the generic type is correct, so the error is reported where the type argument is chosen.
    /// </summary>
    [Theory]
    [InlineData("T?")]
    [InlineData("List<(int, T)>?")]
    [InlineData("Node<T>.Inner?")]
    public void ErrorInTypeArgumentIsReportedWhereItIsUsed(string type) => RequireErrorsAt(1761, $$"""
        [BonObject] public class Node<T>
        {
            [BonMember(1)] public {{type}} X { get; set; }
            [BonObject] public sealed class Inner { [BonMember(1)] public T? Y { get; set; } }
        }
        [BonObject] public sealed class Middle<T> { [BonMember(1)] public Node<T>? Z { get; set; } }
        [BonObject] public sealed class A { [BonMember(1)] public Node<Uri>? MemberOfA { get; set; } }
        [BonObject] public sealed class B { [BonMember(1)] public Middle<List<Uri>>? MemberOfB { get; set; } }
        [BonObject] public sealed class Derived : Node<Uri> { }
        [BonObject] public sealed class C { [BonMember(1)] public Derived? MemberOfC { get; set; } }
        [BonDerivedType(1, typeof(Cat<Uri>))] public interface IAnimal { }
        [BonObject] public sealed class Cat<T> : IAnimal { [BonMember(1)] public T? X { get; set; } }
        [BonObject] public sealed class D { [BonMember(1)] public IAnimal? MemberOfD { get; set; } }
        """, null, "IAnimal", "MemberOfA", "MemberOfB", "Derived");

    /// <summary>
    /// The type arguments are correct, so the error is reported at the member of the generic type.
    /// </summary>
    [Theory]
    [InlineData(1761, "Uri")]
    [InlineData(1761, "SortedSet<T>")]
    [InlineData(8468, "T[,]")]
    public void ErrorInMemberOfGenericTypeIsReportedAtTheMember(int number, string type) => RequireErrorsAt(number, $$"""
        [BonObject] public sealed class Node<T> { [BonMember(1)] public {{type}}? MemberOfNode { get; set; } }
        [BonObject] public sealed class A { [BonMember(1)] public Node<int>? X { get; set; } }
        [BonObject] public sealed class B { [BonMember(1)] public Node<int>? X { get; set; } }
        """, null, "MemberOfNode");

    [Theory]
    [InlineData(1761, "[BonMember(1)] public Uri? X { get; set; }")]
    [InlineData(3348, "[BonMember(1)] protected internal int X { get; set; }")]
    [InlineData(8791, "public required int X { get; set; }")]
    public void ErrorInBaseClassOfOtherProjectIsReportedAtTheDerivedType(int number, string member) => RequireErrorsAt(number, """
        [BonObject] public sealed class Derived<T> : Base { [BonMember(2)] public T? Y { get; set; } }
        [BonObject] public sealed class A { [BonMember(1)] public Derived<int>? X { get; set; } }
        [BonObject] public sealed class B { [BonMember(1)] public Derived<int>? X { get; set; } }
        """, $"public abstract class Base {{ {member} }}", "Derived");

    /// <summary>
    /// The user cannot change the class Page, so the error is reported where that class is chosen.
    /// </summary>
    [Theory]
    [InlineData(1761, "[BonMember(1)] public Uri? X { get; set; }")]
    [InlineData(1761, "[BonMember(1)] public List<Uri>? X { get; set; }")]
    [InlineData(3348, "[BonMember(1)] protected internal int X { get; set; }")]
    public void ErrorInTypeOfOtherProjectIsReportedWhereItIsUsed(int number, string member) => RequireErrorsAt(number, """
        [BonObject] public sealed class Node<T> { [BonMember(1)] public List<T>? Y { get; set; } }
        [BonObject] public sealed class A { [BonMember(1)] public Page? MemberOfA { get; set; } }
        [BonObject] public sealed class B { [BonMember(1)] public Node<Page>? MemberOfB { get; set; } }
        [BonDerivedType(1, typeof(Cat<Page>))] public interface IAnimal { }
        [BonObject] public sealed class Cat<T> : IAnimal { [BonMember(1)] public T? Z { get; set; } }
        [BonObject] public sealed class C { [BonMember(1)] public IAnimal? MemberOfC { get; set; } }
        """, $"[BonObject] public class Page {{ {member} }}", "IAnimal", "MemberOfA", "MemberOfB");

    /// <summary>
    /// The type argument is Point, while the member of the generic type has the type Nullable&lt;Point&gt;.
    /// </summary>
    [Theory]
    [InlineData("T?")]
    [InlineData("List<T?>?")]
    public void ErrorInStructOfOtherProjectIsReportedWhereItIsUsed(string type) => RequireErrorsAt(1761, $$"""
        [BonObject] public sealed class Node<T> where T : struct { [BonMember(1)] public {{type}} X { get; set; } }
        [BonObject] public sealed class A { [BonMember(1)] public Point? MemberOfA { get; set; } }
        [BonObject] public sealed class B { [BonMember(1)] public Node<Point>? MemberOfB { get; set; } }
        """, "[BonObject] public struct Point { [BonMember(1)] public Uri? Y { get; set; } }", "MemberOfA", "MemberOfB");

    /// <summary>
    /// Requires that the generator reports one error at each of the provided names, and no other errors.
    /// </summary>
    private static void RequireErrorsAt(int number, string code, string? libraryCode, params string[] names)
    {
        RequireErrorsAt(false);
        RequireErrorsAt(true);

        void RequireErrorsAt(bool inIde)
        {
            var diagnostics = GeneratorRunner.Run(code + "\n" + Context, libraryCode, inIde: inIde).Diagnostics;

            Assert.All(diagnostics, diagnostic => Assert.Equal($"BON{number:0000}", diagnostic.Id));
            Assert.Equal(names.Order(), diagnostics.Select(GetCodeAtLocation).Order());
        }
    }

    private static string? GetCodeAtLocation(Diagnostic diagnostic) =>
        diagnostic.Location.SourceTree?.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);

    [Fact]
    public void ErrorIsReportedOnceIfOtherTypesReferToTheType()
    {
        var result = GeneratorRunner.Run("""
            [BonObject] public sealed class A { [BonMember(1)] public Uri? X { get; set; } [BonMember(2)] private int Y { get; set; } }
            [BonObject] public sealed class B { [BonMember(1)] public A? X { get; set; } }
            [BonObject] public sealed class C { [BonMember(1)] public B? X { get; set; } [BonMember(2)] public A? Y { get; set; } }
            """ + Context);

        Assert.Single(result.Diagnostics);
    }

    [Fact]
    public void ErrorIsReportedOnceIfNullableMembersReferToTheType() => RequireError(6948, """
        [BonObject] public sealed class A { [BonMember(1)] public int X { get; set; } [BonMember(1)] public int Y { get; set; } }
        [BonObject] public sealed class B { [BonMember(1)] public A? X { get; set; } }
        [BonObject] public sealed class C { [BonMember(1)] public required A X { get; set; } }
        """, "Multiple members with ID 1 found in type 'TestNamespace.A'.");

    // BON1124

    [Fact]
    public void PrivateTypeIsRejected()
    {
        var diagnostic = RequireError(1124, """
            public class Outer
            {
                [BonObject] private sealed class Hidden { [BonMember(1)] public int X { get; set; } }
            }
            """, "'TestNamespace.Outer.Hidden' should be public or internal");

        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Fact]
    public void ProtectedTypeIsRejected() =>
        RequireError(1124, """
            public class Outer
            {
                [BonObject] protected sealed class Hidden { [BonMember(1)] public int X { get; set; } }
            }
            """, "should be public or internal");

    [Fact]
    public void TypeWithFileModifierIsRejected() =>
        RequireError(1124, "[BonObject] file sealed class A { [BonMember(1)] public int X { get; set; } }", "should be public or internal");

    [Fact]
    public void InternalAndNestedPublicTypesAreAccepted() => RequireSuccess("""
        [BonObject] internal sealed class Internal { [BonMember(1)] public int X { get; set; } }

        public static class Outer
        {
            [BonObject] public sealed class Inner { [BonMember(1)] public int X { get; set; } }
        }
        """);

    // BON1761

    [Fact]
    public void MemberTypeWithoutBonObjectAttributeIsRejected() =>
        RequireError(1761, """
            [BonObject] public sealed class A { [BonMember(1)] public NotMarked Value { get; set; } = null!; }
            public sealed class NotMarked { }
            """, "Type 'TestNamespace.NotMarked' must have a BonObjectAttribute.");

    // Types with type parameters

    [Fact]
    public void PrivateGenericTypeIsRejected() =>
        RequireError(1124, """
            public class Outer { [BonObject] private sealed class Hidden<T> { [BonMember(1)] public T? X { get; set; } } }
            """, "should be public or internal");

    [Fact]
    public void OnlyClosedFormsOfTypesInsideGenericTypesAreIncluded()
    {
        var result = RequireSuccess("""
            public static class Outer<T>
            {
                [BonObject] public enum Color { Red }
                [BonObject] public sealed class Inner { [BonMember(1)] public T? X { get; set; } }
            }

            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public Outer<int>.Color Color { get; set; }
                [BonMember(2)] public Outer<int>.Inner? Inner { get; set; }
            }
            """);

        var code = result.GeneratedSources["TestNamespace.Context.g.cs"];
        Assert.Contains("Outer<int>.Color", code);
        Assert.Contains("Outer<int>.Inner", code);
        Assert.DoesNotContain("Outer<T>", code);
    }

    [Fact]
    public void UnusedEnumInsideGenericClassIsAccepted() =>
        RequireSuccess("public static class Outer<T> { [BonObject] public enum Color { Red } }");

    // BON6948

    [Fact]
    public void DuplicateMemberIdIsRejected() =>
        RequireError(6948, """
            [BonObject]
            public sealed class A
            {
                [BonMember(5)] public int X { get; set; }
                [BonMember(5)] public string? Y { get; set; }
            }
            """, "Multiple members with ID 5 found in type 'TestNamespace.A'.");

    [Fact]
    public void DuplicateMemberIdBetweenFieldAndPropertyIsRejected() =>
        RequireError(6948, """
            [BonObject]
            public sealed class A
            {
                [BonMember(5)] public int X;
                [BonMember(5)] public string? Y { get; set; }
            }
            """, "Multiple members with ID 5");

    [Fact]
    public void DistinctMemberIdsAreAccepted() => RequireSuccess("""
        [BonObject]
        public sealed class A
        {
            [BonMember(0)] public int X { get; set; }
            [BonMember(1)] public string? Y { get; set; }
            [BonMember(int.MaxValue - 1)] public int Z;
        }
        """);

    // BON6697

    [Fact]
    public void ReservedMemberIdIsRejected() =>
        RequireError(6697, """
            [BonObject, BonReservedMembers(2, 3)]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
                [BonMember(3)] public string? Y { get; set; }
            }
            """, "Cannot use reserved ID 3 in type 'TestNamespace.A'.");

    [Fact]
    public void MemberIdsThatAreNotReservedAreAccepted() => RequireSuccess("""
        [BonObject, BonReservedMembers(2, 3)]
        public sealed class A
        {
            [BonMember(1)] public int X { get; set; }
            [BonMember(4)] public string? Y { get; set; }
        }
        """);

    [Fact]
    public void ReservedMemberIdInStructIsRejected() =>
        RequireError(6697, """
            [BonObject, BonReservedMembers(2)]
            public struct A { [BonMember(2)] public int X { get; set; } }
            """, "Cannot use reserved ID 2 in type 'TestNamespace.A'.");

    [Fact]
    public void EmptyReservedMembersAreAccepted() => RequireSuccess("""
        [BonObject, BonReservedMembers]
        public sealed class A { [BonMember(1)] public int X { get; set; } }
        """);

    // BON5347

    [Fact]
    public void NegativeMemberIdIsRejected() =>
        RequireError(5347, """
            [BonObject]
            public sealed class A { [BonMember(-1)] public int X { get; set; } }
            """, "A member ID cannot be negative or int.MaxValue. Error in member 'TestNamespace.A.X'.");

    [Fact]
    public void ReservedMaximumMemberIdIsRejected() =>
        RequireError(5347, """
            [BonObject] public sealed class A { [BonMember(int.MaxValue)] public int X { get; set; } }
            """, "A member ID cannot be negative or int.MaxValue. Error in member 'TestNamespace.A.X'.");

    // BON3348

    [Fact]
    public void BonMemberOnPrivatePropertyIsRejected() =>
        RequireError(3348, """
            [BonObject]
            public sealed class A { [BonMember(1)] private int X { get; set; } }
            """, "The BonMember attribute can only be used on public or internal members. Error in member 'TestNamespace.A.X'.");

    [Fact]
    public void BonMemberOnPrivateFieldIsRejected() =>
        RequireError(3348, """
            [BonObject]
            public sealed class A { [BonMember(1)] private int _x; }
            """, "Error in member 'TestNamespace.A._x'.");

    [Fact]
    public void BonMemberOnProtectedPropertyIsRejected() =>
        RequireError(3348, """
            [BonObject]
            public class A { [BonMember(1)] protected int X { get; set; } }
            """, "Error in member 'TestNamespace.A.X'.");

    [Fact]
    public void BonMemberOnInternalMembersIsAccepted() => RequireSuccess("""
        [BonObject]
        public sealed class A
        {
            [BonMember(1)] internal int X { get; set; }
            [BonMember(2)] internal int Y;
        }
        """);

    // BON2085

    [Theory]
    [InlineData("public static int X { get; set; }")]
    [InlineData("public static int X;")]
    [InlineData("public const int X = 1;")]
    public void BonMemberOnStaticMemberIsRejected(string member) =>
        RequireError(2085, $$"""[BonObject] public sealed class A { [BonMember(1)] {{member}} }""",
            "The BonMember attribute cannot be used on static members. Error in member 'TestNamespace.A.X'.");

    // BON5713

    [Theory]
    [InlineData("public int X { set { } }")]
    [InlineData("public int X { private get; set; }")]
    [InlineData("public int X { protected get; set; }")]
    public void MemberWithoutAccessibleGetterIsRejected(string member) =>
        RequireError(5713, $$"""[BonObject] public class A { [BonMember(1)] {{member}} }""",
            "Member 'TestNamespace.A.X' does not have an accessible getter.");

    [Fact]
    public void InternalAndInheritedGettersAreAccepted() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public virtual int X { get; set; } }

        [BonObject]
        public sealed class A : Base
        {
            public override int X { set { } }
            [BonMember(2)] public int Y { internal get; set; }
        }
        """);

    // BON9778

    [Fact]
    public void BonMemberAndBonIgnoreTogetherIsRejected() =>
        RequireError(9778, """
            [BonObject]
            public sealed class A { [BonMember(1), BonIgnore] public int X { get; set; } }
            """, "Member 'TestNamespace.A.X' cannot have both a BonMember attribute and a BonIgnore attribute.");

    [Fact]
    public void BonMemberAndBonIgnoreInAnyOrderIsRejected() =>
        RequireError(9778, """
            [BonObject]
            public sealed class A { [BonIgnore, BonMember(1)] public int X { get; set; } }
            """, "cannot have both a BonMember attribute and a BonIgnore attribute");

    // BON8791

    [Fact]
    public void RequiredIgnoredPropertyIsRejected() =>
        RequireError(8791, """
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
                [BonIgnore] public required int Ignored { get; set; }
            }
            """, "The 'required' keyword is not allowed on an ignored member. Error in member 'TestNamespace.A.Ignored'.");

    [Fact]
    public void RequiredIgnoredFieldIsRejected() =>
        RequireError(8791, """
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
                [BonIgnore] public required int Ignored;
            }
            """, "Error in member 'TestNamespace.A.Ignored'.");

    [Fact]
    public void RequiredMemberWithoutAttributeIsRejected() =>
        RequireError(8791, """
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
                public required int Forgotten { get; set; }
            }
            """, "Error in member 'TestNamespace.A.Forgotten'.");

    [Fact]
    public void RequiredSerializedMemberIsAccepted() => RequireSuccess("""
        [BonObject]
        public sealed class A { [BonMember(1)] public required int X { get; set; } }
        """);

    // Members without a BonMember attribute are ignored, as documented in the README. There is no diagnostic for a public or
    // internal member that has neither a BonMember nor a BonIgnore attribute. (The unreachable BON3963 was removed.)

    [Fact]
    public void PublicPropertyWithoutAttributeIsIgnoredByDefault()
    {
        var result = RequireSuccess("""
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
                public int NotSerializedProperty { get; set; }
                internal int NotSerializedField;
            }
            """);

        var code = result.GeneratedSources["TestNamespace.Context.g.cs"];
        Assert.DoesNotContain("NotSerializedProperty", code);
        Assert.DoesNotContain("NotSerializedField", code);
    }

    [Fact]
    public void PrivateAndIgnoredMembersWithoutBonMemberAreAccepted() => RequireSuccess("""
        [BonObject]
        public sealed class A
        {
            [BonMember(1)] public int X { get; set; }
            [BonIgnore] public int Ignored { get; set; }
            private int Private { get; set; }
            protected int Protected { get; set; }
            private int _field;
        }
        """);

    [Fact]
    public void RecordEqualityContractNeedsNoAttribute() => RequireSuccess("""
        [BonObject] public record class A([property: BonMember(1)] int X);
        """);

    // BON2677

    [Fact]
    public void ClassWithoutUsableConstructorIsRejected() =>
        RequireError(2677, """
            [BonObject]
            public sealed class A
            {
                public A(int wrongName) { X = wrongName; }
                [BonMember(1)] public int X { get; set; }
            }
            """, "does not have an accessible empty constructor nor a constructor with the correct parameter names and types.");

    [Fact]
    public void ClassWithPrivateEmptyConstructorIsRejected() =>
        RequireError(2677, """
            [BonObject]
            public sealed class A
            {
                private A() { }
                [BonMember(1)] public int X { get; set; }
            }
            """, "'TestNamespace.A' does not have an accessible empty constructor");

    [Fact]
    public void ConstructorWithWrongParameterTypeIsRejected() =>
        RequireError(2677, """
            [BonObject]
            public sealed class A
            {
                public A(string x) { }
                [BonMember(1)] public int X { get; set; }
            }
            """, "does not have an accessible empty constructor nor a constructor with the correct");

    [Theory]
    [InlineData("public A(ref int x) { X = x; }")]
    [InlineData("public A(out int x) { x = 0; }")]
    [InlineData("public A(ref readonly int x) { X = x; }")]
    public void ConstructorWithRefParameterIsRejected(string constructor) =>
        RequireError(2677, $$"""
            [BonObject]
            public sealed class A
            {
                {{constructor}}
                [BonMember(1)] public int X { get; set; }
            }
            """, "does not have an accessible empty constructor nor a constructor with the correct");

    [Theory]
    [InlineData("public A(ref int x) { X = x; }")]
    [InlineData("public A(out int x) { x = 0; }")]
    [InlineData("public A(ref readonly int x) { X = x; }")]
    public void ConstructorWithRefParameterIsIgnoredIfThereIsAnEmptyConstructor(string constructor) => RequireSuccess($$"""
        [BonObject]
        public sealed class A
        {
            public A() { }
            {{constructor}}
            [BonMember(1)] public int X { get; set; }
        }
        """);

    [Fact]
    public void ConstructorWithInParameterIsAccepted() => RequireSuccess("""
        [BonObject]
        public sealed class A
        {
            public A(in int x) { X = x; }
            [BonMember(1)] public int X { get; }
        }
        """);

    [Fact]
    public void RequiredAllMembersConstructorThatDoesNotMatchIsRejected() =>
        RequireError(2677, """
            [BonObject(RequireAllMembersConstructor = true)]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
            }
            """, "does not have an accessible constructor with the correct parameter names and types.");

    [Fact]
    public void RequiredAllMembersConstructorThatMatchesIsAccepted() => RequireSuccess("""
        [BonObject(RequireAllMembersConstructor = true)]
        public sealed class A
        {
            public A(int x) { X = x; }
            [BonMember(1)] public int X { get; }
        }
        """);

    [Fact]
    public void ConstructorParameterNamesAreMatchedCaseInsensitively() => RequireSuccess("""
        [BonObject]
        public sealed class A
        {
            public A(int x, string y) { X = x; Y = y; }
            [BonMember(1)] public int X { get; }
            [BonMember(2)] public string Y { get; }
        }
        """);

    [Fact]
    public void ConstructorWithTwoParametersForTheSameMemberIsRejected() =>
        RequireError(2677, """
            [BonObject]
            public sealed class A
            {
                public A(int X, int x) { }
                [BonMember(1)] public int X { get; set; }
                [BonMember(2)] public int Y { get; set; }
            }
            """, "does not have an accessible empty constructor nor a constructor with the correct");

    // BON6172

    [Fact]
    public void MemberWithoutSetterAndWithoutMatchingConstructorIsRejected() =>
        RequireError(6172, """
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; } = 5;
            }
            """, "Member 'X' of class 'TestNamespace.A' does not have an accessible setter.");

    // BON9999 is reported when the generator fails with an unexpected exception. There is no known input that causes this.

    // Inherited members

    [Fact]
    public void InheritedMembersAreAccepted() => RequireSuccess("""
        public abstract class Root<T> { [BonMember(1)] public T? Value { get; set; } }
        public abstract class Middle : Root<int> { [BonMember(2)] public int Field; }
        [BonObject] public sealed class A : Middle { [BonMember(3)] public required string X { get; set; } }
        """);

    [Fact]
    public void DuplicateIdInBaseClassIsRejected() =>
        RequireError(6948, """
            public abstract class Base { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class A : Base { [BonMember(1)] public int Y { get; set; } }
            """, "Multiple members with ID 1 found in type 'TestNamespace.A'.");

    [Fact]
    public void IdReservedByBaseClassIsRejected() =>
        RequireError(6697, """
            [BonReservedMembers(2)]
            public abstract class Base { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class A : Base { [BonMember(2)] public int Y { get; set; } }
            """, "Cannot use reserved ID 2 in type 'TestNamespace.A'.");

    [Fact]
    public void ConstructorWithoutInheritedMemberIsRejected() =>
        RequireError(2677, """
            public abstract class Base { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class A(int y) : Base { [BonMember(2)] public int Y { get; } = y; }
            """, "The class 'TestNamespace.A' does not have an accessible empty constructor");

    [Fact]
    public void OverriddenMembersAreAccepted() => RequireSuccess("""
        public abstract class Base
        {
            [BonMember(1)] public virtual int X { get; set; }
            [BonMember(2)] public virtual int Y { get; set; }
            public virtual required int Z { get; set; }
        }

        [BonObject]
        public sealed class A : Base
        {
            [BonMember(1)] public override int X { get; set; }
            public override int Y { get; set; }
            [BonMember(3)] public override required int Z { get; set; }
        }
        """);

    // BON4471

    [Fact]
    public void HiddenMemberIsRejected() =>
        RequireError(4471, """
            public abstract class Base { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class A : Base { public new string? X { get; set; } }
            """, "'TestNamespace.Base.X' cannot be serialized as part of type 'TestNamespace.A' because it is hidden by 'TestNamespace.A.X'.");

    [Fact]
    public void MemberHiddenByMemberWithOtherIdIsRejected() =>
        RequireError(4471, """
            public abstract class Base { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class A : Base { [BonMember(2)] public new int X { get; set; } }
            """, "because it is hidden by 'TestNamespace.A.X'");

    [Fact]
    public void MemberHiddenByMemberWithSameIdIsAccepted() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public int X { get; set; } }
        [BonObject] public sealed class A : Base { [BonMember(1)] public new long X { get; set; } }
        """);

    [Theory]
    [InlineData("public int X { protected get; set; }")]
    [InlineData("public static int X { get; set; }")]
    public void ReplacedMemberDoesNotHaveToBeReadable(string member) => RequireSuccess($$"""
        public abstract class Base { [BonMember(1)] {{member}} }
        [BonObject] public sealed class A : Base { [BonMember(1)] public new int X { get; set; } }
        """);

    [Fact]
    public void PrivateMemberDoesNotHideInheritedMember() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public int X { get; set; } }
        [BonObject] public sealed class A : Base { private new int X { get; set; } }
        """);
}
