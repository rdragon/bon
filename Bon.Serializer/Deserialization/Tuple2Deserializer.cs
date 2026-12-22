namespace Bon.Serializer.Deserialization;

internal sealed class Tuple2Deserializer(DeserializerStore deserializerStore) : IUseReflection
{
    public Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType)
    {
        if (!sourceSchema.IsTuple2 ||
            targetType.TryGetTuple2Type() is not { } tuple2Type)
        {
            return null;
        }

        return (Delegate?)this.GetPrivateMethod(nameof(CreateTuple2ReaderFor))
            .MakeGenericMethod(tuple2Type.Item1Type, tuple2Type.Item2Type)
            .InvokeUnwrapped(this, [sourceSchema, tuple2Type.IsNullable])!;
    }

    private Delegate CreateTuple2ReaderFor<T1, T2>(Schema sourceSchema, bool targetIsNullable)
    {
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        var readItem1 = deserializerStore.GetDeserializer<T1>(sourceSchema.SchemaArguments[0]);
        var readItem2 = deserializerStore.GetDeserializer<T2>(sourceSchema.SchemaArguments[1]);
        var sourceIsNullable = sourceSchema.IsNullable;

        if (sourceIsNullable && targetIsNullable)
        {
            return (Read<(T1, T2)?>)(input =>
            {
                if (input.Reader.ReadByte() == NativeWriter.NULL)
                {
                    return null;
                }

                var item1 = readItem1(input);
                var item2 = readItem2(input);

                return (item1, item2);
            });
        }

        if (sourceIsNullable)
        {
            return (Read<(T1, T2)>)(input =>
            {
                if (input.Reader.ReadByte() == NativeWriter.NULL)
                {
                    return default;
                }

                var item1 = readItem1(input);
                var item2 = readItem2(input);

                return (item1, item2);
            });
        }

        if (targetIsNullable)
        {
            return (Read<(T1, T2)?>)(input =>
            {
                var item1 = readItem1(input);
                var item2 = readItem2(input);

                return (item1, item2);
            });
        }

        return (Read<(T1, T2)>)(input =>
        {
            var item1 = readItem1(input);
            var item2 = readItem2(input);

            return (item1, item2);
        });
    }
}
