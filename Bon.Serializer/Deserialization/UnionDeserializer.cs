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

        var deserializers = new Read<T?>[sourceSchema.Members.Count];
        var targetMembers = targetSchema.Members.ToDictionary(member => member.Id);

        for (var i = 0; i < deserializers.Length; i++)
        {
            var member = sourceSchema.Members[i];

            if (targetMembers.TryGetValue(member.Id, out var targetMember))
            {
                var type = deserializerStore.Conversions.MemberTypes[(typeof(T), member.Id)];

                deserializers[i] = (Read<T?>)this.CallPrivateMethod(nameof(GetRecordDeserializer), [typeof(T), type], member.Schema);
            }
            else
            {
                deserializers[i] = deserializerStore.GetSkipper<T>(member.Schema);
            }
        }

        return input =>
        {
            if (IntSerializer.Read(input.Reader) is not int id)
            {
                return default;
            }

            var index = sourceSchema.FindMemberIndex(id);

            return index >= 0 ? deserializers[index](input) : throw new DeserializationFailedException($"Unknown union ID {id}.");
        };
    }

    private Read<TUnion?> GetRecordDeserializer<TUnion, T>(Schema sourceSchema) where T : TUnion
    {
        var deserializer = deserializerStore.GetDeserializer<T>(sourceSchema);

        // Delegate variance does not work for value types, because these have to be boxed.
        return typeof(T).IsValueType ? input => deserializer(input) : (Read<TUnion?>)(object)deserializer;
    }
}
