namespace Bon.Serializer.Schemas;

/// <summary>
/// A schema from a message that contains the layouts itself.
/// </summary>
internal sealed class SelfContainedSchema
{
    /// <summary>
    /// The maximum length of a chain of records that each only contain the next one. Only a struct with a single member that is also a
    /// struct gives such a chain, so real types stay far below this. The first record can also be a class, if it is written as an
    /// implementation of an interface or abstract class.
    /// </summary>
    public const int MaxChainLength = 10;

    private readonly IReadOnlyList<Schema> _customSchemas;

    private SelfContainedSchema(Schema schema, IReadOnlyList<Layout> layouts, IReadOnlyList<Schema> customSchemas)
    {
        Schema = schema;
        Layouts = layouts;
        _customSchemas = customSchemas;
    }

    public Schema Schema { get; }

    public IReadOnlyList<Layout> Layouts { get; }

    /// <param name="customSchemas">All custom schemas inside the schema and the layouts. They receive their members here.</param>
    public static SelfContainedSchema Create(Schema schema, IReadOnlyList<Layout> layouts, IReadOnlyList<Schema> customSchemas)
    {
        foreach (var layout in layouts)
        {
            RequireValidMembers(layout);
        }

        LayoutReader.FillCustomSchemas(customSchemas, layouts);

        if (FindLongChain(customSchemas) is { } first)
        {
            throw new DeserializationFailedException(
                $"Layout {first.LayoutId} starts a chain of more than {MaxChainLength} records that each only contain the next one.");
        }

        // Every layout is checked only once, because a message can refer many times to a layout with many members.
        var unions = customSchemas.Where(schema => schema.IsUnion).DistinctBy(schema => schema.LayoutId);

        // A union inside a union would give endless recursion while creating a deserializer.
        if (unions.Any(schema => schema.Members.Any(member => member.Schema.SchemaType != SchemaType.Record)))
        {
            throw new DeserializationFailedException("The members of a union must be records.");
        }

        return new SelfContainedSchema(schema, layouts, customSchemas);
    }

    /// <summary>
    /// The layouts of a layout file are not checked, because that file is written by Bon itself. A message can come from anywhere.
    /// </summary>
    private static void RequireValidMembers(Layout layout)
    {
        // Every value takes up at least one byte. Without this check a small message could contain a huge number of values.
        if (layout.Members.Count == 0)
        {
            throw new DeserializationFailedException($"Layout {layout.Id} has no members.");
        }

        for (var i = 1; i < layout.Members.Count; i++)
        {
            if (layout.Members[i].Id <= layout.Members[i - 1].Id)
            {
                throw new DeserializationFailedException($"The members of layout {layout.Id} are not in ascending order.");
            }
        }
    }

    /// <summary>
    /// Returns the first record of a chain that is longer than <see cref="MaxChainLength"/>, or null if there is no such chain.
    /// A record that only contains another record does not add any bytes to the message. Without this check a small message could contain
    /// a huge number of values, because a single byte could be read as thousands of nested records.
    /// Anything else between two records, such as a second member or a nullable record, takes up at least one byte.
    /// So a nullable record or a union that contains the first record does not belong to the chain.
    /// </summary>
    /// <param name="customSchemas">All custom schemas inside a schema and its layouts.</param>
    // A record with several members that contains itself, without a nullable record in between, is not rejected here. Reading it takes a few
    // milliseconds and then fails, because the data is nested too deeply. Accepted, because the error is clear, and a message with deeply
    // nested data takes just as long.
    //
    // The members of a union are records, also if they are classes. So a class around a chain of the maximum length is rejected if it is
    // written as an interface, but not if it is written as itself. Accepted, because no real type has such a chain and the error is clear.
    public static Schema? FindLongChain(IEnumerable<Schema> customSchemas) =>
        customSchemas
            .Where(schema => schema.SchemaType == SchemaType.Record)
            .DistinctBy(schema => schema.LayoutId)
            .FirstOrDefault(StartsLongChain);

    private static bool StartsLongChain(Schema record)
    {
        for (var length = 1; record.Members is [{ Schema: { SchemaType: SchemaType.Record } next }]; length++)
        {
            if (length == MaxChainLength)
            {
                return true;
            }

            record = next;
        }

        return false;
    }

    /// <summary>
    /// Replaces the layout IDs by IDs that no other schema has, because deserializers are cached by layout ID.
    /// The new IDs are negative, so they are never equal to the ID of a layout from a layout file.
    /// The IDs of <see cref="Layouts"/> do not change.
    /// </summary>
    /// <param name="usedLayoutIdCount">The number of IDs that the serializer has already used for this. Is increased.</param>
    /// <exception cref="OverflowException">The serializer has used all negative IDs, which takes gigabytes of headers.</exception>
    public Schema GetSchemaWithUniqueLayoutIds(ref long usedLayoutIdCount)
    {
        var offset = Interlocked.Add(ref usedLayoutIdCount, Layouts.Count) - Layouts.Count;

        foreach (var schema in _customSchemas)
        {
            schema.LayoutId = checked((int)-(offset + schema.LayoutId));
        }

        return Schema;
    }
}
