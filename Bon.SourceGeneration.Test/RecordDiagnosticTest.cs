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

        Assert.Contains("Person", result.GeneratedSources["Context.g.cs"]);
    }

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
            [BonMember(int.MaxValue)] public int Z;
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
            """, "Cannot used reserved ID 3 in type 'TestNamespace.A'.");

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
            """, "Negative member IDs are not supported. Error in member 'TestNamespace.A.X'.");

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

    // BON3963
    // This diagnostic is meant for a public or internal member that has neither a BonMember nor a BonIgnore attribute.
    // However, members without a BonMember attribute are currently always ignored ("ignore by default"), so the diagnostic
    // is unreachable. These tests document the actual behavior. If BON3963 is ever enabled, they need to change.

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

        var code = result.GeneratedSources["Context.g.cs"];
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

    [Fact]
    public void ForcedNonEmptyConstructorThatDoesNotMatchIsRejected() =>
        RequireError(2677, """
            [BonObject(ForceNonEmptyConstructor = true)]
            public sealed class A
            {
                [BonMember(1)] public int X { get; set; }
            }
            """, "does not have an accessible constructor with the correct parameter names and types.");

    [Fact]
    public void ForcedNonEmptyConstructorThatMatchesIsAccepted() => RequireSuccess("""
        [BonObject(ForceNonEmptyConstructor = true)]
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

    // BON6172

    [Fact]
    public void MemberWithoutSetterAndWithoutMatchingConstructorIsRejected() =>
        RequireError(6172, """
            [BonObject]
            public sealed class A
            {
                [BonMember(1)] public int X { get; } = 5;
            }
            """, "Member 'X' of class 'TestNamespace.A' does not have a setter.");

    // BON9999 is reported when the generator fails with an unexpected exception. There is no known input that causes this.
}
