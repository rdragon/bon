namespace Bon.Serializer.Deserialization;

/// <summary>
/// Deserializes a dictionary.
/// A dictionary is serialized as an array of key/value tuples, so the source schema of a dictionary is an array schema
/// with a (non-nullable) two-element tuple schema as schema argument.
/// </summary>
internal sealed class DictionaryDeserializer(DeserializerStore deserializerStore) : IUseReflection
{
    public Delegate? TryCreateDeserializer(Schema sourceSchema, Type targetType)
    {
        if (!IsArrayOfEntries(sourceSchema, out var entrySchema) || !targetType.IsGenericType)
        {
            return null;
        }

        var arguments = targetType.GetGenericArguments();

        if (arguments.Length != 2)
        {
            return null;
        }

        var keyType = arguments[0];
        var valueType = arguments[1];

        return (Delegate?)this.GetPrivateMethod(nameof(TryCreateDictionaryReaderFor))
            .MakeGenericMethod(keyType, valueType)
            .InvokeUnwrapped(this, [entrySchema, targetType])!;
    }

    private static bool IsArrayOfEntries(Schema schema, out Schema? entrySchema)
    {
        entrySchema = schema.IsArray ? schema.SchemaArguments[0] : null;

        return entrySchema?.SchemaType == SchemaType.Tuple2;
    }

    private Read<Dictionary<TKey, TValue>?>? TryCreateDictionaryReaderFor<TKey, TValue>(Schema entrySchema, Type targetType)
        where TKey : notnull
    {
        // See bookmark 662741575 for all places where a dictionary is serialized/deserialized.
        // A dictionary is serialized as an array of key/value tuples.

        if (!typeof(Dictionary<TKey, TValue>).IsAssignableTo(targetType))
        {
            return null;
        }

        var readKey = deserializerStore.GetDeserializer<TKey>(entrySchema.SchemaArguments[0]);
        var readValue = deserializerStore.GetDeserializer<TValue>(entrySchema.SchemaArguments[1]);

        return input =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            var dictionary = new Dictionary<TKey, TValue>(count);

            for (var i = 0; i < count; i++)
            {
                var key = readKey(input);
                var value = readValue(input);

                if (key is null)
                {
                    throw new DeserializationFailedException("A dictionary key is null.");
                }

                dictionary[key] = value;
            }

            return dictionary;
        };
    }
}
