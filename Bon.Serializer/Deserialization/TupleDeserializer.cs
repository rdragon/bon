namespace Bon.Serializer.Deserialization;

internal sealed class TupleDeserializer(DeserializerStore deserializerStore) : IUseReflection
{
    public Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType)
    {
        if (!sourceSchema.IsTuple ||
            targetType.TryGetTupleType() is not { } tuple ||
            tuple.ItemTypes.Length != sourceSchema.SchemaArguments.Count)
        {
            return null;
        }

        var methodName = tuple.ItemTypes.Length == 2 ? nameof(CreateTuple2ReaderFor) : nameof(CreateTuple3ReaderFor);

        return this.CallPrivateMethod(methodName, tuple.ItemTypes, sourceSchema, tuple.IsNullable);
    }

    private Delegate CreateTuple2ReaderFor<T1, T2>(Schema sourceSchema, bool targetIsNullable)
    {
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        var readItem1 = deserializerStore.GetDeserializer<T1>(sourceSchema.SchemaArguments[0]);
        var readItem2 = deserializerStore.GetDeserializer<T2>(sourceSchema.SchemaArguments[1]);
        var sourceIsNullable = sourceSchema.IsNullable;

        if (targetIsNullable)
        {
            return (Read<(T1, T2)?>)(input =>
            {
                if (sourceIsNullable && input.Reader.ReadByte() == NativeSerializer.NULL)
                {
                    return null;
                }

                var item1 = readItem1(input);
                var item2 = readItem2(input);

                return (item1, item2);
            });
        }

        return (Read<(T1, T2)>)(input =>
        {
            if (sourceIsNullable && input.Reader.ReadByte() == NativeSerializer.NULL)
            {
                return default;
            }

            var item1 = readItem1(input);
            var item2 = readItem2(input);

            return (item1, item2);
        });
    }

    private Delegate CreateTuple3ReaderFor<T1, T2, T3>(Schema sourceSchema, bool targetIsNullable)
    {
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        var readItem1 = deserializerStore.GetDeserializer<T1>(sourceSchema.SchemaArguments[0]);
        var readItem2 = deserializerStore.GetDeserializer<T2>(sourceSchema.SchemaArguments[1]);
        var readItem3 = deserializerStore.GetDeserializer<T3>(sourceSchema.SchemaArguments[2]);
        var sourceIsNullable = sourceSchema.IsNullable;

        if (targetIsNullable)
        {
            return (Read<(T1, T2, T3)?>)(input =>
            {
                if (sourceIsNullable && input.Reader.ReadByte() == NativeSerializer.NULL)
                {
                    return null;
                }

                var item1 = readItem1(input);
                var item2 = readItem2(input);
                var item3 = readItem3(input);

                return (item1, item2, item3);
            });
        }

        return (Read<(T1, T2, T3)>)(input =>
        {
            if (sourceIsNullable && input.Reader.ReadByte() == NativeSerializer.NULL)
            {
                return default;
            }

            var item1 = readItem1(input);
            var item2 = readItem2(input);
            var item3 = readItem3(input);

            return (item1, item2, item3);
        });
    }
}
