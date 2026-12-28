namespace Bon.Serializer.Serialization;

internal sealed class WriterStore : IUseReflection
{
    /// <summary>
    /// Contains for every type that can be serialized a writer.
    /// There are a couple of ways in which this dictionary is filled:
    /// 1. by the method <see cref="AddNativeWriters"/>,
    /// 2. by the source generation context, see WriterGenerator,
    /// 3. by the method <see cref="CreateWriter"/>.
    /// </summary>
    private readonly ConcurrentDictionary<Type, Delegate> _writers = new();

    private Func<Type, Delegate>? _createWriter;

    public void AddNativeWriters()
    {
        // Bookmark 659516266 (native serialization)
        // All non-generic types for which the source generation context does not provide a writer should be added here.
        // This is the same set of types as can be found at bookmark 293228595.
        // Lambdas are used because a delegate of a static method is slower, and the JIT compiler cannot inline it.
        Add<string>(static (writer, value) => NativeSerializer.WriteString(writer, value));
        Add<bool>(static (writer, value) => NativeSerializer.WriteBool(writer, value));
        Add<byte>(static (writer, value) => NativeSerializer.WriteByte(writer, value));
        Add<sbyte>(static (writer, value) => NativeSerializer.WriteSByte(writer, value));
        Add<short>(static (writer, value) => NativeSerializer.WriteShort(writer, value));
        Add<ushort>(static (writer, value) => NativeSerializer.WriteUShort(writer, value));
        Add<int>(static (writer, value) => NativeSerializer.WriteInt(writer, value));
        Add<uint>(static (writer, value) => NativeSerializer.WriteUInt(writer, value));
        Add<long>(static (writer, value) => NativeSerializer.WriteLong(writer, value));
        Add<ulong>(static (writer, value) => NativeSerializer.WriteULong(writer, value));
        Add<float>(static (writer, value) => NativeSerializer.WriteFloat(writer, value));
        Add<double>(static (writer, value) => NativeSerializer.WriteDouble(writer, value));
        Add<decimal>(static (writer, value) => NativeSerializer.WriteDecimal(writer, value));
        Add<Guid>(static (writer, value) => NativeSerializer.WriteGuid(writer, value));
        Add<char>(static (writer, value) => NativeSerializer.WriteChar(writer, value));
        Add<DateTime>(static (writer, value) => NativeSerializer.WriteDateTime(writer, value));
        Add<DateTimeOffset>(static (writer, value) => NativeSerializer.WriteDateTimeOffset(writer, value));
        Add<TimeSpan>(static (writer, value) => NativeSerializer.WriteTimeSpan(writer, value));
        Add<DateOnly>(static (writer, value) => NativeSerializer.WriteDateOnly(writer, value));
        Add<TimeOnly>(static (writer, value) => NativeSerializer.WriteTimeOnly(writer, value));

        Add<bool?>(static (writer, value) => NativeSerializer.WriteNullableBool(writer, value));
        Add<byte?>(static (writer, value) => NativeSerializer.WriteNullableByte(writer, value));
        Add<sbyte?>(static (writer, value) => NativeSerializer.WriteNullableSByte(writer, value));
        Add<short?>(static (writer, value) => NativeSerializer.WriteNullableShort(writer, value));
        Add<ushort?>(static (writer, value) => NativeSerializer.WriteNullableUShort(writer, value));
        Add<int?>(static (writer, value) => NativeSerializer.WriteNullableInt(writer, value));
        Add<uint?>(static (writer, value) => NativeSerializer.WriteNullableUInt(writer, value));
        Add<long?>(static (writer, value) => NativeSerializer.WriteNullableLong(writer, value));
        Add<ulong?>(static (writer, value) => NativeSerializer.WriteNullableULong(writer, value));
        Add<float?>(static (writer, value) => NativeSerializer.WriteNullableFloat(writer, value));
        Add<double?>(static (writer, value) => NativeSerializer.WriteNullableDouble(writer, value));
        Add<decimal?>(static (writer, value) => NativeSerializer.WriteNullableDecimal(writer, value));
        Add<Guid?>(static (writer, value) => NativeSerializer.WriteNullableGuid(writer, value));
        Add<char?>(static (writer, value) => NativeSerializer.WriteNullableChar(writer, value));
        Add<DateTime?>(static (writer, value) => NativeSerializer.WriteNullableDateTime(writer, value));
        Add<DateTimeOffset?>(static (writer, value) => NativeSerializer.WriteNullableDateTimeOffset(writer, value));
        Add<TimeSpan?>(static (writer, value) => NativeSerializer.WriteNullableTimeSpan(writer, value));
        Add<DateOnly?>(static (writer, value) => NativeSerializer.WriteNullableDateOnly(writer, value));
        Add<TimeOnly?>(static (writer, value) => NativeSerializer.WriteNullableTimeOnly(writer, value));
    }

    public void Add<T>(Action<BonWriter, T> writer)
    {
        _writers[typeof(T)] = writer;
    }

    public void Add(Type type, Delegate writer)
    {
        _writers[type] = writer;
    }

    /// <summary>
    /// Returns a writer that writes a value of type <typeparamref name="T"/> using the schema corresponding to <typeparamref name="T"/>.
    /// If <typeparamref name="T"/> is a reference type, this is the nullable version of the schema, so the value can be null.
    /// </summary>
    public Action<BonWriter, T> GetWriter<T>()
    {
        _createWriter ??= CreateWriter;

        var writer = _writers.GetOrAdd(typeof(T), _createWriter);

        return (Action<BonWriter, T>)writer;
    }

    /// <summary>
    /// Creates a writer for an array, tuple, list or dictionary.
    /// </summary>
    private Delegate CreateWriter(Type type)
    {
        if (KeyValuePairHelper.TryGetConversion(type) is KeyValuePairConversion conversion)
        {
            return conversion.TransformWriter(CreateWriter(conversion.WireType));
        }

        if (type.TryGetElementTypeOfArray() is Type elementType)
        {
            return type.IsSet() ? this.CallPrivateMethod(nameof(CreateSetWriterFor), [elementType]) : CreateArrayWriter(elementType);
        }

        if (type.TryGetTypeArgumentsOfDictionary() is (Type keyType, Type valueType))
        {
            return this.CallPrivateMethod(nameof(CreateDictionaryWriterFor), [keyType, valueType]);
        }

        if (type.TryGetTupleType() is { } tuple)
        {
            var methodName = tuple.ItemTypes.Length == 2 ? nameof(CreateTuple2WriterFor) : nameof(CreateTuple3WriterFor);

            return this.CallPrivateMethod(methodName, tuple.ItemTypes, tuple.IsNullable);
        }

        throw new InvalidOperationException($"No writer for '{type}' could be constructed. Perhaps this type is missing a [BonObject] attribute, or a [BonIncludeType] attribute on the serializer context?");
    }

    private Delegate CreateArrayWriter(Type elementType)
    {
        var methodName = IsNumber(elementType) ? nameof(CreateNumbersWriterFor) : nameof(CreateArrayWriterFor);

        return this.CallPrivateMethod(methodName, [elementType]);
    }

    /// <summary>
    /// Returns whether values of this type can be written all at once, see <see cref="BonWriter.WriteNumbers"/>.
    /// The type code of an enum is that of its underlying type.
    /// </summary>
    private static bool IsNumber(Type type) => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Double;

    private Delegate CreateNumbersWriterFor<T>() where T : unmanaged =>
        (Action<BonWriter, IEnumerable<T>?>)NativeSerializer.WriteNumbers;

    private Delegate CreateArrayWriterFor<TElement>()
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        var writeElement = GetWriter<TElement>();

        return (BonWriter writer, IEnumerable<TElement>? collection) =>
        {
            if (collection is null)
            {
                IntSerializer.WriteNull(writer);
                return;
            }

            var elements = NativeSerializer.GetSpan(collection);
            IntSerializer.Write(writer, elements.Length);

            foreach (var element in elements)
            {
                writeElement(writer, element);
            }
        };
    }

    private Delegate CreateSetWriterFor<TElement>()
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        var writeElement = GetWriter<TElement>();

        return (BonWriter writer, IEnumerable<TElement>? set) =>
        {
            if (set is null)
            {
                IntSerializer.WriteNull(writer);
                return;
            }

            var count = GetCount(set);
            IntSerializer.Write(writer, count);
            var actualCount = 0;

            // Enumerating via the interface is slower.
            if (set is HashSet<TElement> hashSet)
            {
                foreach (var element in hashSet)
                {
                    writeElement(writer, element);
                    actualCount++;
                }
            }
            else
            {
                foreach (var element in set)
                {
                    writeElement(writer, element);
                    actualCount++;
                }
            }

            if (actualCount != count)
            {
                throw new InvalidOperationException("Set was modified.");
            }
        };
    }

    private Delegate CreateDictionaryWriterFor<TKey, TValue>() where TKey : notnull
    {
        // See bookmark 662741575 for all places where a dictionary is serialized/deserialized.
        // A dictionary is serialized as an array of key/value tuples.

        var writeKey = GetWriter<TKey>();
        var writeValue = GetWriter<TValue>();

        return (BonWriter writer, IEnumerable<KeyValuePair<TKey, TValue>>? entries) =>
        {
            if (entries is null)
            {
                IntSerializer.WriteNull(writer);
                return;
            }

            var count = GetCount(entries);
            IntSerializer.Write(writer, count);
            var actualCount = 0;

            // Enumerating via the interface is slower.
            if (entries is Dictionary<TKey, TValue> dictionary)
            {
                foreach (var (key, value) in dictionary)
                {
                    writeKey(writer, key);
                    writeValue(writer, value);
                    actualCount++;
                }
            }
            else
            {
                foreach (var (key, value) in entries)
                {
                    writeKey(writer, key);
                    writeValue(writer, value);
                    actualCount++;
                }
            }

            if (actualCount != count)
            {
                throw new InvalidOperationException("Dictionary was modified.");
            }
        };
    }

    // An IDictionary and an ISet are an ICollection<T>. An IReadOnlyDictionary and an IReadOnlySet are an IReadOnlyCollection<T>.
    private static int GetCount<T>(IEnumerable<T> collection) =>
        collection is ICollection<T> x ? x.Count : ((IReadOnlyCollection<T>)collection).Count;

    private Delegate CreateTuple2WriterFor<T1, T2>(bool isNullable)
    {
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        var writeItem1 = GetWriter<T1>();
        var writeItem2 = GetWriter<T2>();

        if (isNullable)
        {
            return (BonWriter writer, (T1, T2)? tuple) =>
            {
                if (tuple is null)
                {
                    writer.Write(NativeSerializer.NULL);

                    return;
                }

                writer.Write(NativeSerializer.NOT_NULL);
                writeItem1(writer, tuple.Value.Item1);
                writeItem2(writer, tuple.Value.Item2);
            };
        }

        return (BonWriter writer, (T1, T2) tuple) =>
        {
            writeItem1(writer, tuple.Item1);
            writeItem2(writer, tuple.Item2);
        };
    }

    private Delegate CreateTuple3WriterFor<T1, T2, T3>(bool isNullable)
    {
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        var writeItem1 = GetWriter<T1>();
        var writeItem2 = GetWriter<T2>();
        var writeItem3 = GetWriter<T3>();

        if (isNullable)
        {
            return (BonWriter writer, (T1, T2, T3)? tuple) =>
            {
                if (tuple is null)
                {
                    writer.Write(NativeSerializer.NULL);

                    return;
                }

                writer.Write(NativeSerializer.NOT_NULL);
                writeItem1(writer, tuple.Value.Item1);
                writeItem2(writer, tuple.Value.Item2);
                writeItem3(writer, tuple.Value.Item3);
            };
        }

        return (BonWriter writer, (T1, T2, T3) tuple) =>
        {
            writeItem1(writer, tuple.Item1);
            writeItem2(writer, tuple.Item2);
            writeItem3(writer, tuple.Item3);
        };
    }
}
