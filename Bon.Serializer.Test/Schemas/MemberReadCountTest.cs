using System.Text.Json.Nodes;

namespace Bon.Serializer.Test.Schemas;

/// <summary>
/// The sender of a self-contained message chooses how many members a union has, and how often the message refers to it. These tests count
/// how often the members are read, so that such a message cannot take much time.
/// </summary>
public sealed class MemberReadCountTest
{
    private const int MemberCount = 10_000;
    private const int MaxReadCount = 14; // 2^14 is larger than the number of members.

    [Fact]
    public void MembersOfUnionAreCheckedOnceForAllReferences()
    {
        var expected = CountReads(referenceCount: 1);

        Assert.InRange(expected, 1, int.MaxValue);
        Assert.Equal(expected, CountReads(referenceCount: 1000));

        static int CountReads(int referenceCount)
        {
            var record = Schema.Create(SchemaType.Record, null, 2);
            var members = CreateMembers(10, record);
            var unions = Enumerable.Range(0, referenceCount).Select(_ => Schema.Create(SchemaType.Union, null, 1)).ToArray();

            SelfContainedSchema.Create(unions[0], [new(1, members), new(2, [new(1, Schema.Int)])], [.. unions, record]);

            return members.ReadCount;
        }
    }

    [Fact]
    public void MemberOfUnionIsFoundWithBinarySearch()
    {
        var members = CreateMembers(MemberCount, Schema.Int);
        var union = Schema.Create(SchemaType.Union, null, 1);
        union.Members = members;

        for (var i = 0; i < MemberCount; i++)
        {
            RequireIndex(i, 2 * i);
            RequireIndex(-1, 2 * i + 1);
        }

        void RequireIndex(int expected, int id)
        {
            members.ReadCount = 0;

            Assert.Equal(expected, union.FindMemberIndex(id));
            Assert.InRange(members.ReadCount, 1, MaxReadCount);
        }
    }

    /// <summary>
    /// A dictionary with the members would be slow if the sender chooses IDs that all end up in the same bucket. Searching it does not read
    /// any members, so these tests fail if it is used.
    /// </summary>
    [Fact]
    public void SkipperUsesBinarySearch()
    {
        var (union, members) = CreateUnion();
        var skip = new SkipperStore().GetSkipper(union);

        RequireBinarySearch(members, (reader, _) => skip(new BonInput(reader)));
    }

    /// <inheritdoc cref="SkipperUsesBinarySearch"/>
    [Fact]
    public void UnionDeserializerUsesBinarySearch()
    {
        var (union, members) = CreateUnion();

        // The target type has no members, so all members of the message are skipped.
        var schemaStore = new SchemaStore();
        schemaStore.AddSchema(typeof(IAnimal), Schema.Create(SchemaType.Union, null, 3));
        var store = new DeserializerStore(schemaStore, new TestBonSerializerContext().SourceGenerationContext);
        var read = store.GetDeserializer<IAnimal?>(union);

        RequireBinarySearch(members, (reader, _) => Assert.Null(read(new BonInput(reader))));
    }

    /// <inheritdoc cref="SkipperUsesBinarySearch"/>
    [Fact]
    public void JsonConversionsUseBinarySearch()
    {
        var (union, members) = CreateUnion();

        RequireBinarySearch(members, (reader, _) => BonToJsonDeserializer.Deserialize(reader, union));
        RequireBinarySearch(members, (_, id) =>
        {
            using var writer = new BonWriter();
            JsonToBonSerializer.Serialize(writer, new JsonArray(id, new JsonArray(5)), union);
        });
    }

    private static (Schema Union, CountingList Members) CreateUnion()
    {
        var members = CreateMembers(MemberCount, Schema.Create(SchemaType.Record, null, 2, [new(1, Schema.Int)]));

        return (Schema.Create(SchemaType.Union, null, 1, members), members);
    }

    /// <param name="action">Receives a reader for a value of the union, and the ID of the member that the value has.</param>
    private static void RequireBinarySearch(CountingList members, Action<BonReader, int> action)
    {
        foreach (var index in new[] { 0, 1234, MemberCount - 1 })
        {
            var id = 2 * index;
            using var writer = new BonWriter();
            IntSerializer.Write(writer, id);
            NativeSerializer.WriteInt(writer, 5);
            var reader = new BonReader(writer.ToArray());
            members.ReadCount = 0;

            action(reader, id);

            // The member that was found can be read once more, to get its schema.
            Assert.InRange(members.ReadCount, 1, MaxReadCount + 1);
        }
    }

    /// <summary>
    /// Returns members with the IDs 0, 2, 4, ...
    /// </summary>
    private static CountingList CreateMembers(int count, Schema schema) =>
        new([.. Enumerable.Range(0, count).Select(i => new SchemaMember(2 * i, schema))]);

    private sealed class CountingList(SchemaMember[] members) : IReadOnlyList<SchemaMember>
    {
        /// <summary>
        /// The number of times that a member was read.
        /// </summary>
        public int ReadCount { get; set; }

        public int Count => members.Length;

        public SchemaMember this[int index]
        {
            get
            {
                ReadCount++;
                return members[index];
            }
        }

        public IEnumerator<SchemaMember> GetEnumerator()
        {
            for (var i = 0; i < Count; i++)
            {
                yield return this[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
