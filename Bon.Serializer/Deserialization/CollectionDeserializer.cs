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
        if (sourceSchema.IsArray && TryParseAsCollectionType(typeof(T)) is { } tuple)
        {
            return (Delegate)this.GetPrivateMethod(nameof(CreateCollectionReaderFor))
                .MakeGenericMethod(tuple.ElementType)
                .InvokeUnwrapped(this, [sourceSchema, tuple.CollectionKind])!;
        }

        return null;
    }

    private static (Type ElementType, CollectionKind CollectionKind)? TryParseAsCollectionType(Type type)
    {
        if (type.IsArray && type.GetElementType() is Type elementType)
        {
            return (elementType, CollectionKind.Array);
        }

        if (type.IsGenericType)
        {
            var genericTypeDefinition = type.GetGenericTypeDefinition();
            var genericArguments = type.GetGenericArguments();
            elementType = genericArguments[0];

            if (genericTypeDefinition == typeof(IEnumerable<>) ||
                genericTypeDefinition == typeof(IReadOnlyList<>) ||
                genericTypeDefinition == typeof(IReadOnlyCollection<>))
            {
                return (elementType, CollectionKind.Array);
            }

            if (genericTypeDefinition == typeof(ICollection<>) ||
                genericTypeDefinition == typeof(IList<>) ||
                genericTypeDefinition == typeof(List<>))
            {
                return (elementType, CollectionKind.List);
            }

            if (genericTypeDefinition == typeof(HashSet<>) ||
                genericTypeDefinition == typeof(ISet<>) ||
                genericTypeDefinition == typeof(IReadOnlySet<>))
            {
                return (elementType, CollectionKind.HashSet);
            }
        }

        return null;
    }

    private Delegate CreateCollectionReaderFor<TElement>(Schema sourceSchema, CollectionKind collectionKind)
    {
        return collectionKind switch
        {
            CollectionKind.Array => CreateArrayReaderFor<TElement>(sourceSchema),
            CollectionKind.List => CreateListReaderFor<TElement>(sourceSchema),
            CollectionKind.HashSet => CreateHashSetReaderFor<TElement>(sourceSchema),
        };
    }

    private Read<TElement[]?> CreateArrayReaderFor<TElement>(Schema sourceSchema)
    {
        if (IsNumber<TElement>(sourceSchema.SchemaArguments[0]))
        {
            return (Read<TElement[]?>)CreateNumberReader<TElement>(nameof(CreateNumberArrayReader));
        }

        if (deserializerStore.TryGetElementsReader<TElement>(sourceSchema.SchemaArguments[0]) is { } readElements)
        {
            return (BonInput input) =>
            {
                if (IntSerializer.ReadCount(input.Reader) is not int count)
                {
                    return null;
                }

                var array = new TElement[count];
                readElements(input, array);

                return array;
            };
        }

        var readElement = deserializerStore.GetDeserializer<TElement>(sourceSchema.SchemaArguments[0]);

        return (BonInput input) =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            if (count == 0)
            {
                return [];
            }

            var array = new TElement[count];

            for (var i = 0; i < count; i++)
            {
                array[i] = readElement(input);
            }

            return array;
        };
    }

    private Read<List<T>?> CreateListReaderFor<T>(Schema sourceSchema)
    {
        if (IsNumber<T>(sourceSchema.SchemaArguments[0]))
        {
            return (Read<List<T>?>)CreateNumberReader<T>(nameof(CreateNumberListReader));
        }

        if (deserializerStore.TryGetElementsReader<T>(sourceSchema.SchemaArguments[0]) is { } readElements)
        {
            return (BonInput input) =>
            {
                if (IntSerializer.ReadCount(input.Reader) is not int count)
                {
                    return null;
                }

                var list = new List<T>(count);
                CollectionsMarshal.SetCount(list, count);
                readElements(input, CollectionsMarshal.AsSpan(list));

                return list;
            };
        }

        var readElement = deserializerStore.GetDeserializer<T>(sourceSchema.SchemaArguments[0]);

        return (BonInput input) =>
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

        return (BonInput input) =>
        {
            if (IntSerializer.ReadCount(input.Reader) is not int count)
            {
                return null;
            }

            var set = new HashSet<T>(count);

            for (var i = 0; i < count; i++)
            {
                set.Add(readElement(input));
            }

            return set;
        };
    }

    /// <summary>
    /// Returns whether the elements are numbers that can be read all at once, see <see cref="BonReader.ReadNumberArray"/>.
    /// </summary>
    private static bool IsNumber<TElement>(Schema elementSchema)
    {
        var numberType = elementSchema.SchemaType switch
        {
            SchemaType.Byte => typeof(byte),
            SchemaType.SByte => typeof(sbyte),
            SchemaType.Short => typeof(short),
            SchemaType.UShort => typeof(ushort),
            SchemaType.Int => typeof(int),
            SchemaType.UInt => typeof(uint),
            SchemaType.Long => typeof(long),
            SchemaType.ULong => typeof(ulong),
            SchemaType.Float => typeof(float),
            SchemaType.Double => typeof(double),
            _ => null,
        };

        return typeof(TElement) == numberType;
    }

    private Delegate CreateNumberReader<TNumber>(string methodName) =>
        (Delegate)this.GetPrivateMethod(methodName).MakeGenericMethod(typeof(TNumber)).InvokeUnwrapped(this, [])!;

    private Read<T[]?> CreateNumberArrayReader<T>() where T : unmanaged, INumber<T> =>
        static input => IntSerializer.ReadCount(input.Reader) is int count ? input.Reader.ReadNumberArray<T>(count) : null;

    private Read<List<T>?> CreateNumberListReader<T>() where T : unmanaged, INumber<T> =>
        static input => IntSerializer.ReadCount(input.Reader) is int count ? input.Reader.ReadNumberList<T>(count) : null;

    public static byte[]? ReadByteArray(BonReader reader)
    {
        if (IntSerializer.ReadCount(reader) is not int count)
        {
            return null;
        }

        return reader.ReadNumberArray<byte>(count);
    }

    public enum CollectionKind { Array, List, HashSet }
}
