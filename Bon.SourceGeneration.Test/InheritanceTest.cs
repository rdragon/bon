namespace Bon.SourceGeneration.Test;

public sealed class InheritanceTest : DiagnosticTestBase
{
    /// <summary>
    /// Every derived class refers to the base class, which refers to every derived class.
    /// The number of paths through these types is far too large to follow all of them.
    /// </summary>
    [Fact]
    public async Task ManyDerivedClassesWithRecursiveBaseMember()
    {
        var ids = Enumerable.Range(1, 30).ToArray();
        var includes = string.Concat(ids.Select(id => $"[BonDerivedType({id}, typeof(C{id}))] "));
        var classes = ids.Select(id => $"[BonObject] public sealed class C{id} : Node {{ [BonMember(2)] public int X {{ get; set; }} }}");
        var code = $$"""
            [BonObject] {{includes}}
            public abstract class Node { [BonMember(1)] public Node? Parent { get; set; } }
            {{string.Join("\n", classes)}}
            """;

        await Task.Run(() => RequireSuccess(code)).WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void IgnoredOverrideOfSerializedMemberIsRejected() =>
        RequireError(9778, """
            public abstract class Base { [BonMember(1)] public virtual int X { get; set; } }
            [BonObject] public sealed class A : Base { [BonIgnore] public override int X { get; set; } }
            """, "Member 'TestNamespace.A.X' cannot have both a BonMember attribute and a BonIgnore attribute.");

    [Fact]
    public void SerializedOverrideOfIgnoredMemberIsAccepted() => RequireSuccess("""
        public abstract class Base { [BonIgnore] public virtual int X { get; set; } }
        [BonObject] public sealed class A : Base { [BonMember(1)] public override int X { get; set; } }
        """);

    [Theory]
    [InlineData("protected")]
    [InlineData("private")]
    public void InheritedMemberWithInaccessibleSetterIsRejected(string accessibility) =>
        RequireError(6172, $$"""
            public abstract class Base { [BonMember(1)] public int X { get; {{accessibility}} set; } }
            [BonObject] public sealed class A : Base { }
            """, "Member 'X' of class 'TestNamespace.A' does not have an accessible setter.");

    [Fact]
    public void InaccessibleSetterIsAcceptedIfThereIsAConstructor() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public int X { get; protected set; } }
        [BonObject] public sealed class A : Base { public A(int x) => X = x; }
        """);

    [Fact]
    public void OverrideOfRequiredMemberDoesNotNeedAttribute() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public virtual required string X { get; set; } }
        public abstract class Middle : Base { public override required string X { get; set; } }
        [BonObject] public sealed class A : Middle { public override required string X { get; set; } }
        """);

    [Fact]
    public void OverrideWithoutSetterUsesInheritedSetter() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] public virtual int X { get; set; } }
        [BonObject] public sealed class A : Base { public override int X { get => 1; } }
        """);

    [Fact]
    public void OverrideInGenericBaseClassIsAccepted() => RequireSuccess("""
        public abstract class Base<T> { [BonMember(1)] public virtual T? X { get; set; } }
        [BonObject] public sealed class A : Base<int> { public override int X { get; set; } }
        """);

    [Fact]
    public void OverrideWithMoreSpecificTypeUsesThatType() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Dog))] public abstract class Animal { }
        [BonObject] public sealed class Dog : Animal { }
        public abstract class Base { [BonMember(1)] public abstract Animal X { get; } }
        [BonObject] public sealed class A(Dog x) : Base { public override Dog X { get; } = x; }
        """);

    [Fact]
    public void MemberHiddenByMethodIsRejected() =>
        RequireError(4471, """
            public abstract class Base { [BonMember(1)] public int X { get; set; } }
            [BonObject] public sealed class A : Base { public new int X() => 1; }
            """, "because it is hidden by 'TestNamespace.A.X()'");

    [Fact]
    public void StaticOnDeserializedIsIgnored()
    {
        var result = RequireSuccess("""
            public abstract class Base { public static void OnDeserialized() { } }
            [BonObject] public sealed class A : Base { [BonMember(1)] public int X { get; set; } }
            """);

        Assert.DoesNotContain("OnDeserialized", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void ReservedIdZeroInBaseOfClassWithoutMembersIsAccepted() => RequireSuccess("""
        [BonReservedMembers(0)] public abstract class Base { }
        [BonObject] public sealed class A : Base { }
        """);

    // Required members that are not serialized

    [Fact]
    public void InheritedIgnoredRequiredMemberIsRejected() =>
        RequireError(8791, """
            public abstract class Base { public required int X { get; set; } }
            [BonObject] public sealed class A : Base { [BonMember(1)] public int Y { get; set; } }
            """, "The 'required' keyword is not allowed on an ignored member. Error in member 'TestNamespace.Base.X'.");

    [Fact]
    public void InheritedIgnoredRequiredMemberIsAcceptedIfEmptyConstructorSetsIt() => RequireSuccess("""
        public abstract class Base { public required int X { get; set; } }

        [BonObject]
        public sealed class A : Base
        {
            [System.Diagnostics.CodeAnalysis.SetsRequiredMembers] public A() => X = 1;
            [BonMember(1)] public int Y { get; set; }
        }
        """);

    [Fact]
    public void InheritedIgnoredRequiredMemberIsRejectedIfOnlyUnusedConstructorSetsIt() =>
        RequireError(8791, """
            public abstract class Base { public required int X { get; set; } }

            [BonObject]
            public sealed class A : Base
            {
                [System.Diagnostics.CodeAnalysis.SetsRequiredMembers] public A() => X = 1;
                public A(int y) => Y = y;
                [BonMember(1)] public int Y { get; set; }
            }
            """, "Error in member 'TestNamespace.Base.X'.");

    // Base classes in another project

    [Fact]
    public void PublicMemberOfOtherProjectIsAccepted()
    {
        var result = RequireSuccess(
            "[BonObject] public sealed class A : Base { [BonMember(2)] public int Y { get; set; } }",
            "public abstract class Base { [BonMember(1)] public int X { get; set; } public void OnDeserialized() { } }");

        Assert.Contains("value.X", result.GeneratedSources["TestNamespace.Context.g.cs"]);
        Assert.Contains("result.OnDeserialized()", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void ProtectedInternalMemberOfOtherProjectIsRejected() =>
        RequireError(
            3348,
            "[BonObject] public sealed class A : Base { [BonMember(2)] public int Y { get; set; } }",
            "Error in member 'TestNamespace.Base.X'. This member is declared in another project, so it must be public.",
            "public abstract class Base { [BonMember(1)] protected internal int X { get; set; } }");

    [Fact]
    public void ProtectedInternalOnDeserializedOfOtherProjectIsIgnored() => RequireSuccess(
        "[BonObject] public sealed class A : Base { [BonMember(2)] public int Y { get; set; } }",
        "public abstract class Base { protected internal void OnDeserialized() { } }");

    [Fact]
    public void InternalMembersOfOtherProjectAreAcceptedIfVisible()
    {
        var result = RequireSuccess("[BonObject] public sealed class A : Base { }", GeneratorRunner.InternalsVisible + """
            public abstract class Base
            {
                [BonMember(1)] internal int X { get; set; }
                [BonMember(2)] protected internal int Y { get; set; }
                internal void OnDeserialized() { }
            }
            """);

        Assert.Contains("value.X", result.GeneratedSources["TestNamespace.Context.g.cs"]);
        Assert.Contains("value.Y", result.GeneratedSources["TestNamespace.Context.g.cs"]);
        Assert.Contains("result.OnDeserialized()", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void ProtectedInternalMembersOfSameProjectAreAccepted() => RequireSuccess("""
        public abstract class Base { [BonMember(1)] protected internal int X { get; set; } protected internal void OnDeserialized() { } }
        [BonObject] public sealed class A : Base { }
        """);
}
