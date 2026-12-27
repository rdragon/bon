using System.Reflection;
using Bon.Serializer;

namespace Bon.SourceGeneration.Test;

/// <summary>
/// Tests what happens at run time with the members of another project.
/// </summary>
public sealed class MemberAccessTest
{
    private const string Context = "\n[BonSerializerContext] public partial class Context : IBonSerializerContext { }";
    private const string DerivedClass = "[BonObject] public class A : Base { [BonMember(9)] public int Y { get; set; } }";

    [Theory]
    [InlineData("internal int X { get; set; }")]
    [InlineData("private protected int X { get; set; }")]
    [InlineData("private int X { get; set; }")]
    [InlineData("internal int X;")]
    [InlineData("internal static int X;")]
    public Task InaccessibleMemberOfBaseClass(string member) =>
        RequireFailure(DerivedClass, $"public class Base {{ [BonMember(1)] {member} }}", "A", "Base");

    [Fact]
    public Task InaccessibleMemberOfIndirectBaseClass() => RequireFailure(
        DerivedClass,
        "public class Root { [BonMember(1)] internal int X { get; set; } } public class Base : Root { }",
        "A",
        "Root");

    [Fact]
    public Task InaccessibleMemberOfGenericBaseClass() => RequireFailure(
        "[BonObject] public class A : Base<int> { }",
        "public class Base<T> { [BonMember(1)] internal T? X { get; set; } }",
        "A",
        "Base`1[System.Int32]");

    [Theory]
    [InlineData("class")]
    [InlineData("struct")]
    public Task InaccessibleMemberOfReferencedType(string keyword) => RequireFailure(
        "[BonObject] public class A { [BonMember(1)] public Other Other { get; set; } = new(); }",
        $"[BonObject] public {keyword} Other {{ [BonMember(1)] internal int X {{ get; set; }} [BonMember(2)] public int Y {{ get; set; }} }}",
        "Other",
        "Other");

    [Fact]
    public Task InaccessibleMemberWithTheIdOfAnotherMember() =>
        RequireFailure(DerivedClass, "public class Base { [BonMember(9)] internal int X { get; set; } }", "A", "Base");

    [Fact]
    public Task InaccessibleMemberWithTheNameOfAnotherMember() => RequireFailure(
        "[BonObject] public class A : Base { [BonMember(2)] public int X { get; set; } }",
        "public class Base { [BonMember(1)] internal int X { get; set; } }",
        "A",
        "Base");

    [Fact]
    public Task PublicMember() =>
        RequireRoundTrip(DerivedClass, "public class Base { [BonMember(1)] public int X { get; set; } }");

    [Fact]
    public Task InternalMemberWithAccess() => RequireRoundTrip(
        DerivedClass,
        GeneratorRunner.InternalsVisible + "public class Base { [BonMember(1)] internal int X { get; set; } }");

    [Fact]
    public Task InaccessibleMemberWithoutAttribute() =>
        RequireRoundTrip(DerivedClass, "public class Base { [BonMember(1)] public int X { get; set; } internal int Z { get; set; } }");

    [Theory]
    [InlineData("override int X { get; set; }")]
    [InlineData("override int X { set => base.X = value; }")]
    [InlineData("new int X { get; set; }")]
    public Task ReplacedMember(string member) => RequireRoundTrip(
        $"[BonObject] public class A : Base {{ [BonMember(1)] public {member} }}",
        "public class Base { [BonMember(1)] public virtual int X { get; set; } }");

    [Theory]
    [InlineData("[BonMember(2)] public override int X { get; set; }")]
    [InlineData("[BonMember(2)] public override int X { set => base.X = value; }")]
    [InlineData("public override int X { get; set; }")]
    public Task OverrideWithoutTheSameId(string member) => RequireRoundTrip(
        $"[BonObject] public class A : Base {{ {member} }}",
        "public class Base { [BonMember(1)] public virtual int X { get; set; } }");

    [Fact]
    public Task OverridesThatRepeatDifferentAccessors() => RequireRoundTrip(
        "[BonObject] public class A : Middle { [BonMember(2)] public override int X { get => base.X; } }",
        """
        public class Base { [BonMember(1)] public virtual int X { get; set; } }
        public class Middle : Base { [BonMember(3)] public override int X { set => base.X = value; } }
        """);

    [Fact]
    public Task OverrideThatOnlyRepeatsAnInaccessibleAccessor() => RequireSuccess(
        "[BonObject] public class A : Middle { public A(int x) => X = x; }",
        """
        public class Base { [BonMember(1)] public virtual int X { get; protected set; } }
        public class Middle : Base { [BonMember(1)] public override int X { protected set => base.X = value; } }
        """);

    /// <summary>
    /// The author of class A cannot know that the base class has a member with the same name and ID.
    /// </summary>
    [Fact]
    public Task InaccessibleMemberWithTheNameAndIdOfAnotherMember() => RequireFailure(
        "[BonObject] public class A : Base { [BonMember(1)] public int X { get; set; } }",
        "public class Base { [BonMember(1)] internal int X { get; set; } }",
        "A",
        "Base");

    [Fact]
    public Task InaccessibleMemberThatHidesAnAccessibleMember() => RequireFailure(
        "[BonObject] public class A : Base { }",
        """
        public class Root { [BonMember(1)] public int X { get; set; } }
        public class Base : Root { [BonMember(1)] internal new int X { get; set; } }
        """,
        "A",
        "Base");

    [Fact]
    public Task BaseClassThatDoesNotUseBonIsNotInspected() => RequireSuccess(
        DerivedClass,
        GeneratorRunner.MissingAssembly + "public class Base { [Missing] internal int X { get; set; } }");

    [Fact]
    public Task NestedTypesAreNotLoaded() => RequireRoundTrip(
        DerivedClass,
        GeneratorRunner.MissingAssembly +
            "public class Base { [BonMember(1)] public int X { get; set; } private class Nested : MissingClass { } }");

    private static async Task RequireSuccess(string code, string libraryCode) =>
        await BonSerializer.CreateAsync(CreateContext(code, libraryCode), new InMemoryLayoutFile());

    private static async Task RequireFailure(string code, string libraryCode, string typeName, string declaringTypeName)
    {
        var layoutFile = new InMemoryLayoutFile();
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BonSerializer.CreateAsync(CreateContext(code, libraryCode), layoutFile));

        Assert.Contains(
            $"Cannot serialize 'TestNamespace.{typeName}' because the source generator has no access to the member 'X' of " +
            $"'TestNamespace.{declaringTypeName}'",
            exception.Message);
        Assert.Contains("give 'GeneratorInput' access", exception.Message);

        // The layouts are not saved, because they are not correct.
        Assert.Equal(new InMemoryLayoutFile().GetEntityTagNow(), layoutFile.GetEntityTagNow());
    }

    /// <summary>
    /// Requires that the member X of class A is serialized.
    /// </summary>
    private static async Task RequireRoundTrip(string code, string libraryCode)
    {
        var context = CreateContext(code, libraryCode);
        var serializer = await BonSerializer.CreateAsync(context, new InMemoryLayoutFile());
        var type = context.GetType().Assembly.GetType("TestNamespace.A", throwOnError: true)!;

        typeof(MemberAccessTest)
            .GetMethod(nameof(RequireRoundTripOfX), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(type)
            .Invoke(null, [serializer]);
    }

    private static void RequireRoundTripOfX<T>(BonSerializer serializer) where T : new()
    {
        var property = GetProperty(typeof(T));
        var value = new T();
        property.SetValue(value, 42);

        Assert.Equal(42, property.GetValue(serializer.Deserialize<T>(serializer.Serialize(value))));
    }

    /// <summary>
    /// Returns the most derived property X that can be both read and written.
    /// </summary>
    private static PropertyInfo GetProperty(Type type)
    {
        var property = type.GetProperty(
            "X",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        return property is { CanRead: true, CanWrite: true } ? property : GetProperty(type.BaseType!);
    }

    private static IBonSerializerContext CreateContext(string code, string libraryCode)
    {
        var assembly = GeneratorRunner.Load(code + Context, libraryCode);

        return (IBonSerializerContext)Activator.CreateInstance(assembly.GetType("TestNamespace.Context", throwOnError: true)!)!;
    }
}
