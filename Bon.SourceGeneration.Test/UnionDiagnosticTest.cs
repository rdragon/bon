namespace Bon.SourceGeneration.Test;

public sealed class UnionDiagnosticTest : DiagnosticTestBase
{
    private const string Animals = """
        [BonObject] public sealed class Dog : IAnimal { }
        [BonObject] public sealed class Cat : IAnimal { }
        public abstract class Pet { }
        [BonObject] public sealed class Hamster : Pet { }
        [BonObject] public sealed class Parrot : Pet { }
        """;

    [Fact]
    public void ValidInterfaceUnionGeneratesCode()
    {
        var result = RequireSuccess("""
            [BonObject, BonDerivedType(1, typeof(Dog)), BonDerivedType(2, typeof(Cat))]
            public interface IAnimal { }
            """ + Animals);

        Assert.Contains("Dog", result.GeneratedSources["TestNamespace.Context.g.cs"]);
    }

    [Fact]
    public void ValidAbstractClassUnionGeneratesCode() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Hamster)), BonDerivedType(2, typeof(Parrot))]
        public abstract class Pet { }
        [BonObject] public sealed class Hamster : Pet { }
        [BonObject] public sealed class Parrot : Pet { }
        """);

    [Fact]
    public void StructsCanBeIncluded() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Point))]
        public interface IShape { }
        [BonObject] public struct Point : IShape { }
        """);

    [Fact]
    public void UnusedGenericInterfaceIsAccepted() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Dog))] public interface IAnimal<T> { }
        [BonObject] public sealed class Dog : IAnimal<int> { }
        """);

    [Fact]
    public void IncludedTypeMustImplementTheClosedFormThatIsUsed() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(Dog))] public interface IAnimal<T> { }
            [BonObject] public sealed class Dog : IAnimal<int> { }
            [BonObject] public sealed class A { [BonMember(1)] public required IAnimal<string> Animal { get; set; } }
            """,
            "The type 'TestNamespace.Dog' must be a non-abstract class or struct implementing 'TestNamespace.IAnimal<string>'.");

    [Theory]
    [InlineData("interface IBox<T>", "IBox<(int X, int Y)>", "IBox<(int, int)>")]
    [InlineData("abstract class BoxBase<T>", "BoxBase<(int X, int Y)>", "BoxBase<(int, int)>")]
    [InlineData("interface IBox<out T>", "IBox<Dog>", "IBox<IAnimal>")]
    public void IncludedTypeOnlyHasToBeAssignable(string declaration, string implemented, string used) => RequireSuccess($$"""
        [BonObject, BonDerivedType(1, typeof(Dog))] public interface IAnimal { }
        [BonObject] public sealed class Dog : IAnimal { }
        [BonObject, BonDerivedType(1, typeof(Box))] public {{declaration}} { }
        [BonObject] public sealed class Box : {{implemented}} { }
        [BonObject] public sealed class A { [BonMember(1)] public {{used}}? Box { get; set; } }
        """);

    [Fact]
    public void UserDefinedConversionIsNotEnough() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(Dog))] public abstract class Animal { }
            [BonObject] public sealed class Dog { public static implicit operator Animal?(Dog dog) => null; }
            """, "implementing 'TestNamespace.Animal'");

    [Fact]
    public void OpenGenericIncludedTypeIsRejected() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(Box<>))] public interface IBox<T> { }
            [BonObject] public sealed class Box<T> : IBox<T> { }
            [BonObject] public sealed class A { [BonMember(1)] public IBox<int>? Box { get; set; } }
            """, "implementing 'TestNamespace.IBox<int>");

    // BON8876

    [Fact]
    public void InterfaceWithoutBonDerivedTypeIsRejected() =>
        RequireError(8876, "[BonObject] public interface IAnimal { }",
            "The interface 'TestNamespace.IAnimal' must have at least one BonDerivedType attribute.");

    [Fact]
    public void AbstractClassWithoutBonDerivedTypeIsRejected() =>
        RequireError(8876, "[BonObject] public abstract class Pet { }",
            "The abstract class 'TestNamespace.Pet' must have at least one BonDerivedType attribute.");

    // BON8958

    [Fact]
    public void DuplicateIncludeIdIsRejected() =>
        RequireError(8958, """
            [BonObject, BonDerivedType(1, typeof(Dog)), BonDerivedType(1, typeof(Cat))]
            public interface IAnimal { }
            """ + Animals,
            "Multiple members with ID 1 for interface 'TestNamespace.IAnimal' found.");

    [Fact]
    public void DuplicateIncludeIdOfAbstractClassIsRejected() =>
        RequireError(8958, """
            [BonObject, BonDerivedType(3, typeof(Hamster)), BonDerivedType(3, typeof(Parrot))]
            public abstract class Pet { }
            [BonObject] public sealed class Hamster : Pet { }
            [BonObject] public sealed class Parrot : Pet { }
            """,
            "Multiple members with ID 3 for abstract class 'TestNamespace.Pet' found.");

    [Fact]
    public void SameIncludeIdsInDifferentUnionsAreAccepted() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Dog))] public interface IAnimal { }
        [BonObject, BonDerivedType(1, typeof(Hamster))] public abstract class Pet { }
        [BonObject] public sealed class Dog : IAnimal { }
        [BonObject] public sealed class Hamster : Pet { }
        """);

    // BON3183

    [Fact]
    public void SameTypeIncludedTwiceIsRejected() =>
        RequireError(3183, """
            [BonObject, BonDerivedType(1, typeof(Dog)), BonDerivedType(2, typeof(Dog))]
            public interface IAnimal { }
            """ + Animals,
            "Multiple IDs for type 'TestNamespace.Dog' of interface 'TestNamespace.IAnimal' found.");

    // BON8275

    [Fact]
    public void NegativeIncludeIdIsRejected() =>
        RequireError(8275, """
            [BonObject, BonDerivedType(-1, typeof(Dog))]
            public interface IAnimal { }
            """ + Animals,
            "Type 'TestNamespace.IAnimal' has a BonDerivedType attribute with a negative ID. This is not supported.");

    [Fact]
    public void IncludeIdZeroIsAccepted() => RequireSuccess("""
        [BonObject, BonDerivedType(0, typeof(Dog))]
        public interface IAnimal { }
        """ + Animals);

    // BON4052

    [Fact]
    public void BonDerivedTypeOnNonAbstractClassIsRejected() =>
        RequireError(4052, """
            [BonObject, BonDerivedType(1, typeof(Dog))]
            public class Animal { }
            [BonObject] public sealed class Dog : Animal { }
            """,
            "The BonDerivedType attribute can only be used on interfaces and abstract classes. Error in type 'TestNamespace.Animal'.");

    // BON3974

    [Fact]
    public void IncludedTypeThatDoesNotImplementTheInterfaceIsRejected() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(Dog)), BonDerivedType(2, typeof(Stone))]
            public interface IAnimal { }
            [BonObject] public sealed class Dog : IAnimal { }
            public sealed class Stone { }
            """,
            "The type 'TestNamespace.Stone' must be a non-abstract class or struct implementing 'TestNamespace.IAnimal'.");

    [Theory]
    [InlineData("Uri")]
    [InlineData("Stone")]
    public void ErrorInIncludedTypeIsReportedOnceAtTheInterface(string type)
    {
        var diagnostic = RequireError(3974, $$"""
            [BonObject, BonDerivedType(1, typeof({{type}}))] public interface IAnimal { }
            public sealed class Stone { }
            [BonObject] public sealed class A { [BonMember(1)] public IAnimal? X { get; set; } }
            [BonObject] public sealed class B { [BonMember(1)] public required IAnimal Y { get; set; } }
            """, "implementing 'TestNamespace.IAnimal'.");

        Assert.Equal("IAnimal", diagnostic.Location.SourceTree!.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Fact]
    public void IncludedTypeThatDoesNotInheritTheAbstractClassIsRejected() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(Stone))]
            public abstract class Pet { }
            public sealed class Stone { }
            """,
            "The type 'TestNamespace.Stone' must be a non-abstract class or struct implementing 'TestNamespace.Pet'.");

    [Fact]
    public void AbstractIncludedTypeIsRejected() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(Mammal))]
            public interface IAnimal { }
            public abstract class Mammal : IAnimal { }
            """,
            "The type 'TestNamespace.Mammal' must be a non-abstract class or struct");

    [Fact]
    public void InterfaceAsIncludedTypeIsRejected() =>
        RequireError(3974, """
            [BonObject, BonDerivedType(1, typeof(IDog))]
            public interface IAnimal { }
            public interface IDog : IAnimal { }
            """,
            "The type 'TestNamespace.IDog' must be a non-abstract class or struct");

    [Fact]
    public void IncludedTypeThatInheritsIndirectlyIsAccepted() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Puppy))]
        public abstract class Pet { }
        [BonObject] public class Dog : Pet { }
        [BonObject] public sealed class Puppy : Dog { }
        """);

    [Fact]
    public void IncludedTypeThatImplementsTheInterfaceThroughItsBaseClassIsAccepted() => RequireSuccess("""
        [BonObject, BonDerivedType(1, typeof(Puppy))]
        public interface IAnimal { }
        [BonObject] public class Dog : IAnimal { }
        [BonObject] public sealed class Puppy : Dog { }
        """);
}
