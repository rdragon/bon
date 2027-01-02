using System.Runtime.InteropServices;

namespace Bon.Serializer.Deserialization;

// See bookmark 791351735 for all places where an array is serialized/deserialized.
internal sealed class CollectionDeserializer(
    DeserializerStore deserializerStore) : IUseReflection
{
    /// <summary>
    /// Returns a method that reads binary data formatted according to the source schema and outputs a value of the target type.
    /// </summary>
    public Delegate? TryCreateDeserializer<T>(Schema sourceSchema)
    {
        if (sourceSchema.IsArray && typeof(T).TryGetElementTypeOfArray() is Type elementType)
        {
            return this.CallPrivateMethod(nameof(CreateCollectionReaderFor), [elementType], sourceSchema, typeof(T));
        }

        return null;
    }

    private Delegate CreateCollectionReaderFor<TElement>(Schema sourceSchema, Type targetType)
    {
        if (targetType.IsSet())
        {
            return CreateHashSetReaderFor<TElement>(sourceSchema);
        }

        // An array is also an ICollection<T> and an IList<T>, but it throws if an element is added.
        if (targetType == typeof(List<TElement>) || targetType == typeof(IList<TElement>) || targetType == typeof(ICollection<TElement>))
        {
            return CreateListReaderFor<TElement>(sourceSchema);
        }

        return CreateArrayReaderFor<TElement>(sourceSchema);
    }

    private Read<TElement[]?> CreateArrayReaderFor<TElement>(Schema sourceSchema)
    {
        if (deserializerStore.TryGetElementsReader<TElement>(sourceSchema.SchemaArguments[0]) is { } readElements)
        {
            var isNumber = typeof(TElement).IsNumberOrEnum();

            return input =>
            {
                if (IntSerializer.ReadCount(input.Reader) is not int count)
                {
                    return null;
                }

                if (isNumber)
                {
                    input.Reader.EnsureCanRead<TElement>(count);
                }

                var array = GC.AllocateUninitializedArray<TElement>(count);
                readElements(input, array);

                return array;
            };
        }

        var readElement = deserializerStore.GetDeserializer<TElement>(sourceSchema.SchemaArguments[0]);

        return input =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            // This makes reading objects of which all arrays are empty about 25% faster. Unlike in the generated code, which does not do
            // this, the extra check does not make reading short arrays measurably slower.
            if (count == 0)
            {
                return [];
            }

            var array = new TElement[count];

            // Storing via a reference (foreach over a span) avoids the type check of an array store, but is slower
            // for most element types: it needs a more expensive write barrier, and the reference has to be kept
            // during the call to readElement. Only arrays of a base type with objects of derived types would be faster.
            for (var i = 0; i < array.Length; i++)
            {
                array[i] = readElement(input);
            }

            return array;
        };
    }

    private Read<List<T>?> CreateListReaderFor<T>(Schema sourceSchema)
    {
        if (deserializerStore.TryGetElementsReader<T>(sourceSchema.SchemaArguments[0]) is { } readElements)
        {
            var isNumber = typeof(T).IsNumberOrEnum();

            return input =>
            {
                if (IntSerializer.ReadCount(input.Reader) is not int count)
                {
                    return null;
                }

                if (isNumber)
                {
                    input.Reader.EnsureCanRead<T>(count);
                }

                var list = new List<T>(count);
                CollectionsMarshal.SetCount(list, count);
                readElements(input, CollectionsMarshal.AsSpan(list));

                return list;
            };
        }

        var readElement = deserializerStore.GetDeserializer<T>(sourceSchema.SchemaArguments[0]);

        return input =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            var list = new List<T>(count);

            for (var i = 0; i < count; i++)
            {
                list.Add(readElement(input));
            }

            return list;
        };
    }

    private Read<HashSet<T>?> CreateHashSetReaderFor<T>(Schema sourceSchema)
    {
        var readElement = deserializerStore.GetDeserializer<T>(sourceSchema.SchemaArguments[0]);

        return input =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            if (CollisionLimiter.CanExceedLimit(input, count))
            {
                return CollisionLimiter.ReadSet(input, count, readElement);
            }

            var set = new HashSet<T>(count);

            for (var i = 0; i < count; i++)
            {
                set.Add(readElement(input));
            }

            return set;
        };
    }
}
