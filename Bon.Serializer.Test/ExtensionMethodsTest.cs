namespace Bon.Serializer.Test;

public sealed class ExtensionMethodsTest
{
    [Theory]
    [InlineData(typeof(int), null)]
    [InlineData(typeof(Tuple<int>), null)]
    [InlineData(typeof(KeyValuePair<int, int>), null)]
    [InlineData(typeof(Dictionary<int, int>), null)]
    [InlineData(typeof(int[]), typeof(int))]
    [InlineData(typeof(IReadOnlyList<int>), typeof(int))]
    [InlineData(typeof(IEnumerable<int>), typeof(int))]
    [InlineData(typeof(List<int>), typeof(int))]
    [InlineData(typeof(IList<int>), typeof(int))]
    [InlineData(typeof(ICollection<int>), typeof(int))]
    [InlineData(typeof(IReadOnlyCollection<int>), typeof(int))]
    [InlineData(typeof(HashSet<int>), typeof(int))]
    [InlineData(typeof(ISet<int>), typeof(int))]
    [InlineData(typeof(IReadOnlySet<int>), typeof(int))]
    [InlineData(typeof(Queue<int>), null)]
    [InlineData(typeof(int[,]), null)]
    public void TryGetElementTypeOfArray(Type type, Type? expectedType)
    {
        Assert.Equal(expectedType, type.TryGetElementTypeOfArray());
    }

    [Theory]
    [InlineData(typeof(int), null)]
    [InlineData(typeof(KeyValuePair<int, int>), null)]
    [InlineData(typeof(int[]), null)]
    [InlineData(typeof(IReadOnlyList<int>), null)]
    [InlineData(typeof(Dictionary<int, int>), typeof(int))]
    [InlineData(typeof(IDictionary<int, int>), typeof(int))]
    [InlineData(typeof(IReadOnlyDictionary<int, int>), typeof(int))]
    [InlineData(typeof(SortedDictionary<int, int>), null)]
    public void TryGetTypeArgumentsOfDictionary(Type type, Type? expectedKeyType)
    {
        Assert.Equal(expectedKeyType, type.TryGetTypeArgumentsOfDictionary()?.KeyType);
    }

    [Theory]
    [InlineData(typeof(int), "int")]
    [InlineData(typeof(string), "string")]
    [InlineData(typeof(int?), "int?")]
    [InlineData(typeof(int[]), "int[]")]
    [InlineData(typeof(int[,]), "int[,]")]
    [InlineData(typeof(int[][]), "int[][]")]
    [InlineData(typeof(Dog), "Bon.Serializer.Test.BonObjects.Dog")]
    [InlineData(typeof(List<string>), "System.Collections.Generic.List<string>")]
    [InlineData(typeof(Dictionary<int, List<Dog?>>), "System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Bon.Serializer.Test.BonObjects.Dog>>")]
    [InlineData(typeof((int, string)), "(int, string)")]
    [InlineData(typeof((int, string, bool)?), "(int, string, bool)?")]
    [InlineData(typeof((int, string)[]), "(int, string)[]")]
    [InlineData(typeof((int, int, int, int, int, int, int)), "(int, int, int, int, int, int, int)")]
    [InlineData(typeof(ValueTuple<int>), "System.ValueTuple<int>")]
    [InlineData(typeof(Outer), "Bon.Serializer.Test.ExtensionMethodsTest.Outer")]
    [InlineData(typeof(Outer.Inner), "Bon.Serializer.Test.ExtensionMethodsTest.Outer.Inner")]
    [InlineData(typeof(GenericOuter<int>.Inner), "Bon.Serializer.Test.ExtensionMethodsTest.GenericOuter<int>.Inner")]
    [InlineData(typeof(GenericOuter<int>.GenericInner<string>), "Bon.Serializer.Test.ExtensionMethodsTest.GenericOuter<int>.GenericInner<string>")]
    [InlineData(typeof(List<>), "System.Collections.Generic.List<T>")]
    public void ToCSharpName(Type type, string expectedName)
    {
        Assert.Equal(expectedName, type.ToCSharpName());
    }

    private sealed class Outer
    {
        public sealed class Inner;
    }

    private sealed class GenericOuter<T>
    {
        public sealed class Inner;

        public sealed class GenericInner<TOther>;
    }
}
