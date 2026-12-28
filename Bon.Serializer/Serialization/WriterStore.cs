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
        Add<string>(NativeSerializer.WriteString);
        Add<bool>(NativeSerializer.WriteBool);
        Add<byte>(NativeSerializer.WriteByte);
        Add<sbyte>(NativeSerializer.WriteSByte);
        Add<short>(NativeSerializer.WriteShort);
        Add<ushort>(NativeSerializer.WriteUShort);
        Add<int>(NativeSerializer.WriteInt);
        Add<uint>(NativeSerializer.WriteUInt);
        Add<long>(NativeSerializer.WriteLong);
        Add<ulong>(NativeSerializer.WriteULong);
        Add<float>(NativeSerializer.WriteFloat);
        Add<double>(NativeSerializer.WriteDouble);
        Add<decimal>(NativeSerializer.WriteDecimal);
        Add<Guid>(NativeSerializer.WriteGuid);
        Add<char>(NativeSerializer.WriteChar);
        Add<DateTime>(NativeSerializer.WriteDateTime);
        Add<DateTimeOffset>(NativeSerializer.WriteDateTimeOffset);
        Add<TimeSpan>(NativeSerializer.WriteTimeSpan);
        Add<DateOnly>(NativeSerializer.WriteDateOnly);
        Add<TimeOnly>(NativeSerializer.WriteTimeOnly);

        Add<bool?>(NativeSerializer.WriteNullableBool);
        Add<byte?>(NativeSerializer.WriteNullableByte);
        Add<sbyte?>(NativeSerializer.WriteNullableSByte);
        Add<short?>(NativeSerializer.WriteNullableShort);
        Add<ushort?>(NativeSerializer.WriteNullableUShort);
        Add<int?>(NativeSerializer.WriteNullableInt);
        Add<uint?>(NativeSerializer.WriteNullableUInt);
        Add<long?>(NativeSerializer.WriteNullableLong);
        Add<ulong?>(NativeSerializer.WriteNullableULong);
        Add<float?>(NativeSerializer.WriteNullableFloat);
        Add<double?>(NativeSerializer.WriteNullableDouble);
        Add<decimal?>(NativeSerializer.WriteNullableDecimal);
        Add<Guid?>(NativeSerializer.WriteNullableGuid);
        Add<char?>(NativeSerializer.WriteNullableChar);
        Add<DateTime?>(NativeSerializer.WriteNullableDateTime);
        Add<DateTimeOffset?>(NativeSerializer.WriteNullableDateTimeOffset);
        Add<TimeSpan?>(NativeSerializer.WriteNullableTimeSpan);
        Add<DateOnly?>(NativeSerializer.WriteNullableDateOnly);
        Add<TimeOnly?>(NativeSerializer.WriteNullableTimeOnly);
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

        if (type.IsSZArray && type.GetElementType() is Type elementType)
        {
            return CreateArrayWriter(elementType);
        }

        if (type.TryGetTuple2Type() is { } tuple2)
        {
            return CreateTuple2Writer(tuple2);
        }

        if (type.TryGetTuple3Type() is { } tuple3)
        {
            return CreateTuple3Writer(tuple3);
        }

        if (type.IsGenericType)
        {
            var genericTypeDefinition = type.GetGenericTypeDefinition();
            var genericArguments = type.GetGenericArguments();

            if (genericTypeDefinition == typeof(IList<>) ||
                genericTypeDefinition == typeof(IEnumerable<>) ||
                genericTypeDefinition == typeof(ICollection<>) ||
                genericTypeDefinition == typeof(IReadOnlyList<>) ||
                genericTypeDefinition == typeof(IReadOnlyCollection<>) ||
                genericTypeDefinition == typeof(List<>))
            {
                elementType = genericArguments[0];

                return CreateArrayWriter(elementType);
            }

            if (genericTypeDefinition == typeof(HashSet<>) ||
                genericTypeDefinition == typeof(ISet<>) ||
                genericTypeDefinition == typeof(IReadOnlySet<>))
            {
                return CreateSetWriter(genericArguments[0]);
            }

            if (genericTypeDefinition == typeof(Dictionary<,>) ||
                genericTypeDefinition == typeof(IDictionary<,>) ||
                genericTypeDefinition == typeof(IReadOnlyDictionary<,>))
            {
                var keyType = genericArguments[0];
                var valueType = genericArguments[1];

                return CreateDictionaryWriter(keyType, valueType);
            }
        }

        throw new InvalidOperationException($"No writer for '{type}' could be constructed. Perhaps this type is missing a [BonObject] attribute, or a [BonIncludeType] attribute on the serializer context?");
    }

    private Delegate CreateArrayWriter(Type elementType)
    {
        var methodName = IsNumber(elementType) ? nameof(CreateNumbersWriterFor) : nameof(CreateArrayWriterFor);

        return (Delegate)this.GetPrivateMethod(methodName)
            .MakeGenericMethod(elementType)
            .InvokeUnwrapped(this, null)!;
    }

    /// <summary>
    /// Returns whether values of this type can be written all at once, see <see cref="BonWriter.WriteNumbers"/>.
    /// </summary>
    private static bool IsNumber(Type type) => !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Double;

    private Delegate CreateNumbersWriterFor<T>() where T : unmanaged, INumber<T> =>
        (Action<BonWriter, IEnumerable<T>?>)NativeWriter.WriteNumbers;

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

            var elements = collection as IReadOnlyList<TElement> ?? collection.ToArray();
            var count = elements.Count;
            IntSerializer.Write(writer, count);

            for (int i = 0; i < count; i++)
            {
                writeElement(writer, elements[i]);
            }
        };
    }

    private Delegate CreateSetWriter(Type elementType)
    {
        return (Delegate)this.GetPrivateMethod(nameof(CreateSetWriterFor))
            .MakeGenericMethod(elementType)
            .InvokeUnwrapped(this, null)!;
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

            foreach (var element in set)
            {
                writeElement(writer, element);
                actualCount++;
            }

            if (actualCount != count)
            {
                throw new InvalidOperationException("Set was modified.");
            }
        };
    }

    private Delegate CreateDictionaryWriter(Type keyType, Type valueType)
    {
        return (Delegate)this.GetPrivateMethod(nameof(CreateDictionaryWriterFor))
            .MakeGenericMethod(keyType, valueType)
            .InvokeUnwrapped(this, null)!;
    }

    private Delegate CreateDictionaryWriterFor<TKey, TValue>()
    {
        // See bookmark 662741575 for all places where a dictionary is serialized/deserialized.
        // A dictionary is serialized as an array of key/value tuples.

        var writeKey = GetWriter<TKey>();
        var writeValue = GetWriter<TValue>();

        return (BonWriter writer, IEnumerable<KeyValuePair<TKey, TValue>>? dictionary) =>
        {
            if (dictionary is null)
            {
                IntSerializer.WriteNull(writer);
                return;
            }

            var count = GetCount(dictionary);
            IntSerializer.Write(writer, count);
            var actualCount = 0;

            foreach (var (key, value) in dictionary)
            {
                writeKey(writer, key);
                writeValue(writer, value);
                actualCount++;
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

    private Delegate CreateTuple2Writer(Tuple2Type tuple2)
    {
        return (Delegate)this.GetPrivateMethod(nameof(CreateTuple2WriterFor))
            .MakeGenericMethod(tuple2.Item1Type, tuple2.Item2Type)
            .InvokeUnwrapped(this, [tuple2.IsNullable])!;
    }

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
                    writer.Write(NativeWriter.NULL);

                    return;
                }

                writer.Write(NativeWriter.NOT_NULL);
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

    private Delegate CreateTuple3Writer(Tuple3Type tuple3)
    {
        return (Delegate)this.GetPrivateMethod(nameof(CreateTuple3WriterFor))
            .MakeGenericMethod(tuple3.Item1Type, tuple3.Item2Type, tuple3.Item3Type)
            .InvokeUnwrapped(this, [tuple3.IsNullable])!;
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
                    writer.Write(NativeWriter.NULL);

                    return;
                }

                writer.Write(NativeWriter.NOT_NULL);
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
