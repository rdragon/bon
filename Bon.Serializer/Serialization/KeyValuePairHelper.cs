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
        var pairType = type.UnwrapNullable(out var isNullable);

        if (pairType.TryGetGenericTypeDefinition() != typeof(KeyValuePair<,>))
        {
            return null;
        }

        return typeof(KeyValuePairHelper).CallPrivateStaticMethod<KeyValuePairConversion>(
            isNullable ? nameof(CreateForNullableKeyValuePair) : nameof(CreateForKeyValuePair),
            pairType.GetGenericArguments());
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
        Delegate transformWriter(Delegate writer)
        {
            var writeWire = (Action<BonWriter, TWire>)writer;
            return (BonWriter bonWriter, TPair value) => writeWire(bonWriter, toWire(value));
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
    Func<Delegate, Delegate> TransformWriter,
    Func<DeserializerStore, Schema, Delegate> CreateReader);
