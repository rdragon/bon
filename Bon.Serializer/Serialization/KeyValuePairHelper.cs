namespace Bon.Serializer.Serialization;

internal static class KeyValuePairHelper
{
    public static Delegate? TryCreateDeserializer(DeserializerStore deserializerStore, Schema sourceSchema, Type targetType)
    {
        if (TryGetConversion(targetType) is { } conversion)
        {
            return conversion.CreateReader(deserializerStore, sourceSchema);
        }

        return null;
    }

    public static KeyValuePairConversion? TryGetConversion(Type type)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
        {
            return typeof(KeyValuePairHelper).CallPrivateStaticMethod<KeyValuePairConversion>(
                nameof(CreateForKeyValuePair),
                type.GetGenericArguments());
        }

        if (type.IsNullableValueType())
        {
            var unwrapped = type.UnwrapNullable(out _);

            if (unwrapped.IsGenericType && unwrapped.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            {
                return typeof(KeyValuePairHelper).CallPrivateStaticMethod<KeyValuePairConversion>(
                    nameof(CreateForNullableKeyValuePair),
                    unwrapped.GetGenericArguments());
            }
        }

        return null;
    }

    private static KeyValuePairConversion CreateForKeyValuePair<TKey, TValue>()
    {
        return CreateConversion<KeyValuePair<TKey, TValue>, (TKey, TValue)>(
            pair => (pair.Key, pair.Value),
            tuple => new KeyValuePair<TKey, TValue>(tuple.Item1, tuple.Item2));
    }

    private static KeyValuePairConversion CreateForNullableKeyValuePair<TKey, TValue>()
    {
        return CreateConversion<KeyValuePair<TKey, TValue>?, (TKey, TValue)?>(
            maybe => maybe is { } pair ? (pair.Key, pair.Value) : null,
            maybe => maybe is { } tuple ? new KeyValuePair<TKey, TValue>(tuple.Item1, tuple.Item2) : null);
    }

    private static KeyValuePairConversion CreateConversion<TPair, TWire>(Func<TPair, TWire> toWire, Func<TWire, TPair> toPair)
    {
        Writer transformWriter(Writer writer)
        {
            var writeWire = writer.Convert<TWire>().Write;
            var writePair = (BinaryWriter binaryWriter, TPair value) => writeWire(binaryWriter, toWire(value));
            return new Writer(writePair, writer.TopLevelNumberType);
        }

        Delegate createReader(DeserializerStore deserializerStore, Schema schema)
        {
            var readWire = deserializerStore.GetDeserializer<TWire>(schema);
            var readPair = (Read<TPair>)(input => toPair(readWire(input)));
            return readPair;
        }

        return new KeyValuePairConversion(typeof(TWire), transformWriter, createReader);
    }
}

internal sealed record class KeyValuePairConversion(
    Type WireType,
    Func<Writer, Writer> TransformWriter,
    Func<DeserializerStore, Schema, Delegate> CreateReader);
