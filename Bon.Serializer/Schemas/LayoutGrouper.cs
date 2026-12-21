namespace Bon.Serializer.Schemas;

/// <summary>
/// Divides layouts into groups of layouts that describe the same type.
/// The input is a set of nodes, each with a layout ID and a list of members. The layout IDs of the nodes can be real
/// (the layouts from the storage) or temporary (the schemas from the source generation context, see bookmark 458282233).
/// The schema of a member can refer to another node by layout ID, or to the node itself if the type is recursive.
///
/// Two nodes end up in the same group if they have the same members and each pair of corresponding member schemas has
/// the same schema type, the same schema arguments and refers to nodes of the same group. This is also the case when the
/// nodes are recursive, even if the recursion has a different length. For example a class A that has a member of
/// type B and a class B that has a member of type A, where the members have equal IDs and nullability, are
/// in the same group as a class that has a member of its own type.
///
/// The groups are found by partition refinement. All nodes start in one group. Every round, the nodes are split on what their
/// members refer to, until a round splits nothing. At most as many rounds as there are nodes are needed.
///
/// This is needed because the source generation context has one node per type, while the storage has one layout per group.
/// Comparing the two by walking the members and stopping at the first recursion gives different results when types with
/// a different recursion length share a layout.
/// </summary>
internal sealed class LayoutGrouper
{
    private readonly Dictionary<int, IReadOnlyList<SchemaMember>> _nodes = [];

    /// <summary>
    /// Adds a node. If a node with the same layout ID was already added, this call has no effect.
    /// </summary>
    public void Add(int layoutId, IReadOnlyList<SchemaMember> members)
    {
        _nodes.TryAdd(layoutId, members);
    }

    /// <summary>
    /// Returns for every node its group. Nodes with the same group number belong to the same group.
    /// The numbers have no meaning outside of one call.
    /// </summary>
    /// <exception cref="DeserializationFailedException">A member refers to a layout ID that was not added.</exception>
    public Dictionary<int, int> Run()
    {
        var groups = _nodes.Keys.ToDictionary(id => id, _ => 0);
        var groupCount = 1;

        while (true)
        {
            var newGroupIds = new Dictionary<ByteKey, int>();
            var newGroups = new Dictionary<int, int>(_nodes.Count);

            foreach (var (layoutId, members) in _nodes)
            {
                var signature = GetSignature(groups[layoutId], members, groups);

                if (!newGroupIds.TryGetValue(signature, out var newGroup))
                {
                    newGroup = newGroupIds.Count;
                    newGroupIds.Add(signature, newGroup);
                }

                newGroups.Add(layoutId, newGroup);
            }

            groups = newGroups;

            // The old group is part of the signature, so a round can only split groups.
            if (newGroupIds.Count == groupCount)
            {
                return groups;
            }

            groupCount = newGroupIds.Count;
        }
    }

    /// <summary>
    /// Creates a value that is equal for nodes that cannot be told apart given the current groups.
    /// </summary>
    private static ByteKey GetSignature(int currentGroup, IReadOnlyList<SchemaMember> members, Dictionary<int, int> groups)
    {
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        WriteInt(writer, currentGroup);
        WriteInt(writer, members.Count);

        foreach (var member in members)
        {
            WriteInt(writer, member.Id);
            WriteSchema(writer, member.Schema, groups);
        }

        return new ByteKey(stream.ToArray());
    }

    private static void WriteSchema(BinaryWriter writer, Schema schema, Dictionary<int, int> groups)
    {
        writer.Write((byte)schema.SchemaType);

        if (schema.IsCustom)
        {
            // A layout that is not known can only be referred to by a corrupt storage.
            if (!groups.TryGetValue(schema.LayoutId, out var layoutGroup))
            {
                throw new DeserializationFailedException($"Unknown layout ID {schema.LayoutId}.");
            }

            WriteInt(writer, layoutGroup);
            return;
        }

        WriteInt(writer, schema.SchemaArguments.Count);

        foreach (var argument in schema.SchemaArguments)
        {
            WriteSchema(writer, argument, groups);
        }
    }

    private static void WriteInt(BinaryWriter writer, int value) => IntSerializer.Write(writer, value);
}
