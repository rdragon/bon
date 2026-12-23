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
            [BonObject, BonInclude(1, typeof(Dog)), BonInclude(2, typeof(Cat))]
            public interface IAnimal { }
            """ + Animals);

        Assert.Contains("Dog", result.GeneratedSources["Context.g.cs"]);
    }

    [Fact]
    public void ValidAbstractClassUnionGeneratesCode() => RequireSuccess("""
        [BonObject, BonInclude(1, typeof(Hamster)), BonInclude(2, typeof(Parrot))]
        public abstract class Pet { }
        [BonObject] public sealed class Hamster : Pet { }
        [BonObject] public sealed class Parrot : Pet { }
        """);

    [Fact]
    public void StructsCanBeIncluded() => RequireSuccess("""
        [BonObject, BonInclude(1, typeof(Point))]
        public interface IShape { }
        [BonObject] public struct Point : IShape { }
        """);

    [Fact]
    public void UnusedGenericInterfaceIsAccepted() => RequireSuccess("""
        [BonObject, BonInclude(1, typeof(Dog))] public interface IAnimal<T> { }
        [BonObject] public sealed class Dog : IAnimal<int> { }
        """);

    [Fact]
    public void IncludedTypeMustImplementTheClosedFormThatIsUsed() =>
        RequireError(3974, """
            [BonObject, BonInclude(1, typeof(Dog))] public interface IAnimal<T> { }
            [BonObject] public sealed class Dog : IAnimal<int> { }
            [BonObject] public sealed class A { [BonMember(1)] public required IAnimal<string> Animal { get; set; } }
            """,
            "The type 'TestNamespace.Dog' must be a non-abstract class or struct implementing 'TestNamespace.IAnimal<string>'.");

    // BON8876

    [Fact]
    public void InterfaceWithoutBonIncludeIsRejected() =>
        RequireError(8876, "[BonObject] public interface IAnimal { }",
            "The interface 'TestNamespace.IAnimal' must have at least one BonInclude attribute.");

    [Fact]
    public void AbstractClassWithoutBonIncludeIsRejected() =>
        RequireError(8876, "[BonObject] public abstract class Pet { }",
            "The abstract class 'TestNamespace.Pet' must have at least one BonInclude attribute.");

    // BON8958

    [Fact]
    public void DuplicateIncludeIdIsRejected() =>
        RequireError(8958, """
            [BonObject, BonInclude(1, typeof(Dog)), BonInclude(1, typeof(Cat))]
            public interface IAnimal { }
            """ + Animals,
            "Multiple members with ID 1 for interface 'TestNamespace.IAnimal' found.");

    [Fact]
    public void DuplicateIncludeIdOfAbstractClassIsRejected() =>
        RequireError(8958, """
            [BonObject, BonInclude(3, typeof(Hamster)), BonInclude(3, typeof(Parrot))]
            public abstract class Pet { }
            [BonObject] public sealed class Hamster : Pet { }
            [BonObject] public sealed class Parrot : Pet { }
            """,
            "Multiple members with ID 3 for abstract class 'TestNamespace.Pet' found.");

    [Fact]
    public void SameIncludeIdsInDifferentUnionsAreAccepted() => RequireSuccess("""
        [BonObject, BonInclude(1, typeof(Dog))] public interface IAnimal { }
        [BonObject, BonInclude(1, typeof(Hamster))] public abstract class Pet { }
        [BonObject] public sealed class Dog : IAnimal { }
        [BonObject] public sealed class Hamster : Pet { }
        """);

    // BON3183

    [Fact]
    public void SameTypeIncludedTwiceIsRejected() =>
        RequireError(3183, """
            [BonObject, BonInclude(1, typeof(Dog)), BonInclude(2, typeof(Dog))]
            public interface IAnimal { }
            """ + Animals,
            "Multiple IDs for type 'TestNamespace.Dog' of interface 'TestNamespace.IAnimal' found.");

    // BON8275

    [Fact]
    public void NegativeIncludeIdIsRejected() =>
        RequireError(8275, """
            [BonObject, BonInclude(-1, typeof(Dog))]
            public interface IAnimal { }
            """ + Animals,
            "Type 'TestNamespace.IAnimal' has a BonInclude attribute with a negative ID. This is not supported.");

    [Fact]
    public void IncludeIdZeroIsAccepted() => RequireSuccess("""
        [BonObject, BonInclude(0, typeof(Dog))]
        public interface IAnimal { }
        """ + Animals);

    // BON3974

    [Fact]
    public void IncludedTypeThatDoesNotImplementTheInterfaceIsRejected() =>
        RequireError(3974, """
            [BonObject, BonInclude(1, typeof(Dog)), BonInclude(2, typeof(Stone))]
            public interface IAnimal { }
            [BonObject] public sealed class Dog : IAnimal { }
            public sealed class Stone { }
            """,
            "The type 'TestNamespace.Stone' must be a non-abstract class or struct implementing 'TestNamespace.IAnimal'.");

    [Fact]
    public void IncludedTypeThatDoesNotInheritTheAbstractClassIsRejected() =>
        RequireError(3974, """
            [BonObject, BonInclude(1, typeof(Stone))]
            public abstract class Pet { }
            public sealed class Stone { }
            """,
            "The type 'TestNamespace.Stone' must be a non-abstract class or struct implementing 'TestNamespace.Pet'.");

    [Fact]
    public void AbstractIncludedTypeIsRejected() =>
        RequireError(3974, """
            [BonObject, BonInclude(1, typeof(Mammal))]
            public interface IAnimal { }
            public abstract class Mammal : IAnimal { }
            """,
            "The type 'TestNamespace.Mammal' must be a non-abstract class or struct");

    [Fact]
    public void InterfaceAsIncludedTypeIsRejected() =>
        RequireError(3974, """
            [BonObject, BonInclude(1, typeof(IDog))]
            public interface IAnimal { }
            public interface IDog : IAnimal { }
            """,
            "The type 'TestNamespace.IDog' must be a non-abstract class or struct");

    [Fact]
    public void IncludedTypeThatInheritsIndirectlyIsAccepted() => RequireSuccess("""
        [BonObject, BonInclude(1, typeof(Puppy))]
        public abstract class Pet { }
        [BonObject] public class Dog : Pet { }
        [BonObject] public sealed class Puppy : Dog { }
        """);

    [Fact]
    public void IncludedTypeThatImplementsTheInterfaceThroughItsBaseClassIsAccepted() => RequireSuccess("""
        [BonObject, BonInclude(1, typeof(Puppy))]
        public interface IAnimal { }
        [BonObject] public class Dog : IAnimal { }
        [BonObject] public sealed class Puppy : Dog { }
        """);
}
