namespace Bon.Serializer.Deserialization;

/// <summary>
/// Deserializes a dictionary.
/// A dictionary is serialized as an array of key/value tuples, so the source schema of a dictionary is an array schema
/// with a two-element tuple schema as schema argument.
/// The entries are read as tuples, so an array of nullable tuples is also accepted. A null tuple then results in the default key and value.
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

        return entrySchema?.IsTuple2 == true;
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

        // A null tuple is not skipped, but becomes the default key and value, like null becomes default everywhere else.
        // So the result is the same as when the array is first read as (TKey, TValue)[] and that is read as a dictionary.
        var readEntry = deserializerStore.GetDeserializer<(TKey, TValue)>(entrySchema);

        return input =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            var dictionary = new Dictionary<TKey, TValue>(count);

            for (var i = 0; i < count; i++)
            {
                var (key, value) = readEntry(input);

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
