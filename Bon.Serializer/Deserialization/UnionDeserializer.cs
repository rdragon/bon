namespace Bon.Serializer.Deserialization;

internal sealed class UnionDeserializer(
     DeserializerStore deserializerStore) : IUseReflection
{
    public Read<T?>? TryCreateDeserializer<T>(Schema sourceSchema, Schema targetSchema)
    {
        // See bookmark 628227999 for all places where a union is serialized/deserialized.

        if (!sourceSchema.IsUnion || !targetSchema.IsUnion)
        {
            return null;
        }

        var deserializers = new Dictionary<int, Read<T?>>();
        var targetMembers = targetSchema.Members.ToDictionary(member => member.Id);

        foreach (var member in sourceSchema.Members)
        {
            if (targetMembers.TryGetValue(member.Id, out var targetMember))
            {
                var type = deserializerStore.Conversions.MemberTypes[(typeof(T), member.Id)];

                deserializers[member.Id] = (Read<T?>)this.CallPrivateMethod(nameof(GetRecordDeserializer), [typeof(T), type], member.Schema);
            }
            else
            {
                deserializers[member.Id] = deserializerStore.GetSkipper<T>(member.Schema);
            }
        }

        return (BonInput input) =>
        {
            if (IntSerializer.Read(input.Reader) is not int id)
            {
                return default;
            }

            return deserializers.TryGetValue(id, out var deserializer) ?
                deserializer(input) : throw new DeserializationFailedException($"Unknown union ID {id}.");
        };
    }

    private Read<TUnion?> GetRecordDeserializer<TUnion, T>(Schema sourceSchema) where T : TUnion
    {
        var deserializer = deserializerStore.GetDeserializer<T>(sourceSchema);

        // Delegate variance does not work for value types, because these have to be boxed.
        return typeof(T).IsValueType ? input => deserializer(input) : (Read<TUnion?>)(object)deserializer;
    }
}
