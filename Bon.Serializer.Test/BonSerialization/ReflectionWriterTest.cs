namespace Bon.Serializer.Test.BonSerialization;

/// <summary>
/// Tests the writers (and the corresponding deserializers) that are built at run time with reflection.
/// The source generator only creates writers for the types that occur in the members of a [BonObject] type.
/// The types in these tests are used as top-level types only (and in combinations that do not occur in any member), so
/// that the writers for them are always created by the <see cref="WriterStore"/>.
/// </summary>
public sealed class ReflectionWriterTest : BonSerializerTestBase
{
    private static readonly Guid GuidA = new("11111111-2222-3333-4444-555555555555");
    private static readonly Guid GuidB = new("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly DateOnly Date = new(2024, 2, 29);

    private static Dictionary<ushort, Guid> UShortGuidDictionary => new() { [7] = GuidA, [9] = GuidB };
    private static (ushort, Guid)[] UShortGuidTuples => [(7, GuidA), (9, GuidB)];

    // Arrays

    // In C# an array of a derived type can be used as an array of its base type.
    [Fact]
    public void ArrayOfDerivedTypeSerializesLikeArrayOfBaseType()
    {
        RequireSameSerialization<IAnimal[], IAnimal[]>(new Cat[] { Cat, OtherCat }, [Cat, OtherCat]);
        RequireSameSerialization<IEnumerable<IAnimal>, IAnimal[]>(new Cat[] { Cat, OtherCat }, [Cat, OtherCat]);
        RequireSameSerialization<IAnimal[], IAnimal[]>(new Cat[0], []);
    }

    // Dictionaries

    [Fact]
    public void DictionaryRoundTrip() => RoundTripSlow(UShortGuidDictionary);

    [Fact]
    public void IDictionaryRoundTrip() => RoundTripSlow<IDictionary<ushort, Guid>>(UShortGuidDictionary);

    [Fact]
    public void IReadOnlyDictionaryRoundTrip() => RoundTripSlow<IReadOnlyDictionary<ushort, Guid>>(UShortGuidDictionary);

    [Fact]
    public void EmptyDictionaryRoundTrip() => RoundTripSlow(new Dictionary<ushort, Guid>());

    [Fact]
    public void EmptyReadOnlyDictionaryRoundTrip() => RoundTripSlow<IReadOnlyDictionary<ushort, Guid>>(new Dictionary<ushort, Guid>());

    [Fact]
    public void NullDictionaryRoundTrip() => RoundTripSlow<Dictionary<ushort, Guid>?>(null);

    [Fact]
    public void NullIDictionaryRoundTrip() => RoundTripSlow<IDictionary<ushort, Guid>?>(null);

    [Fact]
    public void NullIReadOnlyDictionaryRoundTrip() => RoundTripSlow<IReadOnlyDictionary<ushort, Guid>?>(null);

    [Fact]
    public void DictionarySerializesLikeArrayOfTuples() => RequireSameSerialization(UShortGuidDictionary, UShortGuidTuples);

    [Fact]
    public void IDictionarySerializesLikeArrayOfTuples() =>
        RequireSameSerialization<IDictionary<ushort, Guid>, (ushort, Guid)[]>(UShortGuidDictionary, UShortGuidTuples);

    [Fact]
    public void IReadOnlyDictionarySerializesLikeArrayOfTuples() =>
        RequireSameSerialization<IReadOnlyDictionary<ushort, Guid>, (ushort, Guid)[]>(UShortGuidDictionary, UShortGuidTuples);

    [Fact]
    public void NullDictionarySerializesLikeNullArray() =>
        RequireSameSerialization<Dictionary<ushort, Guid>?, (ushort, Guid)[]?>(null, null);

    [Fact]
    public void NullIReadOnlyDictionarySerializesLikeNullArray() =>
        RequireSameSerialization<IReadOnlyDictionary<ushort, Guid>?, (ushort, Guid)[]?>(null, null);

    [Fact]
    public void DictionaryOfDictionariesRoundTrip() =>
        RoundTripSlow(new Dictionary<char, Dictionary<ushort, Guid>> { ['a'] = UShortGuidDictionary, ['b'] = [] });

    [Fact]
    public void DictionaryWithTupleKeysRoundTrip() =>
        RoundTripSlow(new Dictionary<(ushort, Guid), DateOnly> { [(7, GuidA)] = Date });

    [Fact]
    public void ReadOnlyDictionaryWithNullableValuesRoundTrip() =>
        RoundTripSlow<IReadOnlyDictionary<ushort, Guid?>>(new Dictionary<ushort, Guid?> { [1] = null, [2] = GuidA });

    [Fact]
    public void DictionaryThatChangesItsCountIsRejected()
    {
        var dictionary = new MisreportingDictionary<ushort, Guid>(UShortGuidDictionary);

        var exception = Assert.Throws<InvalidOperationException>(() => Serialize<IDictionary<ushort, Guid>>(dictionary));
        Assert.Equal("Dictionary was modified.", exception.Message);
    }

    [Fact]
    public void ReadOnlyDictionaryThatChangesItsCountIsRejected()
    {
        var dictionary = new MisreportingDictionary<ushort, Guid>(UShortGuidDictionary);

        var exception = Assert.Throws<InvalidOperationException>(() => Serialize<IReadOnlyDictionary<ushort, Guid>>(dictionary));
        Assert.Equal("Dictionary was modified.", exception.Message);
    }

    // Tuples

    [Fact]
    public void Tuple3RoundTrip() => RoundTripSlow((ushort.MaxValue, GuidA, Date));

    [Fact]
    public void Tuple3OfNullablesRoundTrip() => RoundTripSlow<(ushort?, string?, DateOnly?)>((null, null, null));

    [Fact]
    public void NullableTuple3RoundTrip() => RoundTripSlow<(ushort, Guid, DateOnly)?>((1, GuidA, Date));

    [Fact]
    public void NullTuple3RoundTrip() => RoundTripSlow<(ushort, Guid, DateOnly)?>(null);

    [Fact]
    public void Tuple3SerializesItsItemsOneAfterTheOther() =>
        Assert.Equal(new byte[] { 1, 2, 3 }, Serialize<(byte, byte, byte)>((1, 2, 3)).Bytes[^3..]);

    [Fact]
    public void NullableTuple3StartsWithANullMarker()
    {
        Assert.Equal(new[] { NOT_NULL, (byte)1, (byte)2, (byte)3 }, Serialize<(byte, byte, byte)?>((1, 2, 3)).Bytes[^4..]);
        Assert.Equal(NULL, Serialize<(byte, byte, byte)?>(null).Bytes[^1]);
    }

    [Fact]
    public void Tuple3InArrayRoundTrip() => RoundTripSlow(new[] { (1UL, GuidA, Date), (2UL, GuidB, Date) });

    [Fact]
    public void Tuple3InDictionaryRoundTrip() =>
        RoundTripSlow(new Dictionary<ushort, (Guid, DateOnly, char)> { [1] = (GuidA, Date, 'x') });

    [Fact]
    public void Tuple2RoundTrip() => RoundTripSlow((GuidA, Date));

    [Fact]
    public void NullableTuple2RoundTrip() => RoundTripSlow<(Guid, DateOnly)?>((GuidA, Date));

    [Fact]
    public void NullTuple2RoundTrip() => RoundTripSlow<(Guid, DateOnly)?>(null);

    // KeyValuePair

    [Fact]
    public void KeyValuePairRoundTrip() => RoundTripSlow(KeyValuePair.Create(GuidA, Date));

    [Fact]
    public void NullableKeyValuePairRoundTrip() => RoundTripSlow<KeyValuePair<Guid, DateOnly>?>(KeyValuePair.Create(GuidA, Date));

    [Fact]
    public void NullKeyValuePairRoundTrip() => RoundTripSlow<KeyValuePair<Guid, DateOnly>?>(null);

    [Fact]
    public void KeyValuePairSerializesLikeTuple() =>
        RequireSameSerialization(KeyValuePair.Create(GuidA, Date), (GuidA, Date));

    [Fact]
    public void NullableKeyValuePairSerializesLikeNullableTuple() =>
        RequireSameSerialization<KeyValuePair<Guid, DateOnly>?, (Guid, DateOnly)?>(KeyValuePair.Create(GuidA, Date), (GuidA, Date));

    [Fact]
    public void ArrayOfKeyValuePairsRoundTrip() =>
        RoundTripSlow(new[] { KeyValuePair.Create(GuidA, Date), KeyValuePair.Create(GuidB, Date) });

    [Fact]
    public void KeyValuePairToTuple() => DeserializeSlow(KeyValuePair.Create(GuidA, Date), (GuidA, Date));

    [Fact]
    public void TupleToKeyValuePair() => DeserializeSlow((GuidA, Date), KeyValuePair.Create(GuidA, Date));

    // byte[]

    [Fact]
    public void ByteArrayRoundTrip() => RoundTripSlow<byte[]>([0, 1, 254, 255]);

    [Fact]
    public void EmptyByteArrayRoundTrip() => RoundTripSlow<byte[]>([]);

    [Fact]
    public void NullByteArrayRoundTrip() => RoundTripSlow<byte[]?>(null);

    [Fact]
    public void LargeByteArrayRoundTrip() => RoundTripSlow(Enumerable.Range(0, 100_000).Select(i => (byte)i).ToArray());

    [Fact]
    public void ByteArraySerializesLikeListOfBytes() => RequireSameSerialization<byte[], List<byte>>([1, 2, 3], [1, 2, 3]);

    [Fact]
    public void NullByteArraySerializesLikeNullList() => RequireSameSerialization<byte[]?, List<byte>?>(null, null);

    [Fact]
    public void ByteArrayIsWrittenAsCountFollowedByBytes()
    {
        var bytes = Serialize<byte[]>([10, 20, 30]).Bytes;

        Assert.Equal(new byte[] { 3, 10, 20, 30 }, bytes[^4..]);
    }

    [Fact]
    public void WriteNumbersIsUsableDirectly()
    {
        var writer = new BonWriter();

        NativeSerializer.WriteNumbers<byte>(writer, [7, 8]);
        NativeSerializer.WriteNumbers<byte>(writer, null);

        Assert.Equal<byte[]>([.. GetCompactIntBytes(2), 7, 8, .. NullInt()], writer.ToArray());
    }

    // The test context contains a [BonObject] with a byte[] member, so the generated code already provides a writer for byte[].
    // To also test the writer that the WriterStore creates itself, the store is used without any generated writers.

    [Fact]
    public void WriterStoreCreatesByteArrayWriter()
    {
        var store = new WriterStore();
        store.AddNativeWriters();

        var write = store.GetWriter<byte[]?>();

        Assert.Equal<byte[]>([.. GetCompactIntBytes(3), 10, 20, 30], Write(write, [10, 20, 30]));
        Assert.Equal<byte[]>([.. GetCompactIntBytes(0)], Write(write, []));
        Assert.Equal(NullInt(), Write(write, null));
    }

    [Fact]
    public void WriterStoreReusesTheByteArrayWriter()
    {
        var store = new WriterStore();
        store.AddNativeWriters();

        Assert.Equal(store.GetWriter<byte[]>(), store.GetWriter<byte[]>());
    }

    private static byte[] Write<T>(Action<BonWriter, T> write, T value)
    {
        var writer = new BonWriter();
        write(writer, value);
        return writer.ToArray();
    }

    // Collections

    [Fact] public void ListRoundTrip() => RoundTripSlow(new List<Guid> { GuidA, GuidB });
    [Fact] public void IListRoundTrip() => RoundTripSlow<IList<Guid>>(new List<Guid> { GuidA, GuidB });
    [Fact] public void ICollectionRoundTrip() => RoundTripSlow<ICollection<Guid>>(new List<Guid> { GuidA, GuidB });
    [Fact] public void IEnumerableRoundTrip() => RoundTripSlow<IEnumerable<Guid>>(new List<Guid> { GuidA, GuidB });
    [Fact] public void IReadOnlyListRoundTrip() => RoundTripSlow<IReadOnlyList<Guid>>(new List<Guid> { GuidA, GuidB });
    [Fact] public void IReadOnlyCollectionRoundTrip() => RoundTripSlow<IReadOnlyCollection<Guid>>(new List<Guid> { GuidA, GuidB });
    [Fact] public void NullListRoundTrip() => RoundTripSlow<List<Guid>?>(null);
    [Fact] public void ArrayOfListsRoundTrip() => RoundTripSlow(new[] { new List<Guid> { GuidA }, [] });

    [Fact]
    public void LazyEnumerableIsSerialized() =>
        Assert.Equal(
            new[] { GuidA, GuidB },
            Serialize<IEnumerable<Guid>>(new[] { GuidA, GuidB }.Select(guid => guid)).DeserializeSlow<Guid[]>());

    /// <summary>
    /// A Dictionary and a HashSet are enumerated in another way than other implementations of the interfaces.
    /// </summary>
    [Fact]
    public void OtherImplementationsOfInterfacesAreSerialized()
    {
        var dictionary = new Dictionary<int, string> { [1] = "a", [2] = "b" };
        var set = new HashSet<string> { "a", "b" };

        Assert.Equal(dictionary, BonSerializer.Deserialize<Dictionary<int, string>>(BonSerializer.Serialize<IDictionary<int, string>>(new SortedDictionary<int, string>(dictionary)))!);
        Assert.Equal(dictionary, BonSerializer.Deserialize<Dictionary<int, string>>(BonSerializer.Serialize<IDictionary<int, string>>(dictionary))!);
        Assert.Equal(set, BonSerializer.Deserialize<HashSet<string>>(BonSerializer.Serialize<ISet<string>>(new SortedSet<string>(set)))!);
        Assert.Equal(set, BonSerializer.Deserialize<HashSet<string>>(BonSerializer.Serialize<ISet<string>>(set))!);
    }

    [Fact]
    public void WriterOfUnsupportedTypeFails()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Serialize(new Queue<Guid>()));

        Assert.Contains("No schema for", exception.Message);
        Assert.Contains("[BonObject]", exception.Message);
    }

    /// <summary>
    /// The bytes that represent a null array.
    /// </summary>
    private static byte[] NullInt()
    {
        var writer = new BonWriter();
        IntSerializer.WriteNull(writer);
        return writer.ToArray();
    }

    /// <summary>
    /// A dictionary that has one more entry according to its <see cref="Count"/> than it can enumerate.
    /// </summary>
    private sealed class MisreportingDictionary<TKey, TValue>(Dictionary<TKey, TValue> inner)
        : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue> where TKey : notnull
    {
        public int Count => inner.Count + 1;
        public bool IsReadOnly => true;

        public TValue this[TKey key]
        {
            get => inner[key];
            set => throw new NotSupportedException();
        }

        public ICollection<TKey> Keys => inner.Keys;
        public ICollection<TValue> Values => inner.Values;
        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => inner.Keys;
        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => inner.Values;

        public bool ContainsKey(TKey key) => inner.ContainsKey(key);
        public bool TryGetValue(TKey key, out TValue value) => inner.TryGetValue(key, out value!);
        public bool Contains(KeyValuePair<TKey, TValue> item) => ((ICollection<KeyValuePair<TKey, TValue>>)inner).Contains(item);

        public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex) =>
            ((ICollection<KeyValuePair<TKey, TValue>>)inner).CopyTo(array, arrayIndex);

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => inner.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public void Add(TKey key, TValue value) => throw new NotSupportedException();
        public void Add(KeyValuePair<TKey, TValue> item) => throw new NotSupportedException();
        public bool Remove(TKey key) => throw new NotSupportedException();
        public bool Remove(KeyValuePair<TKey, TValue> item) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
    }
}
