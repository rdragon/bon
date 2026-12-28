namespace Bon.Serializer.Deserialization;

partial class DeserializerStore
{
    /// <param name="deserializer">
    /// A method that reads binary data with as schema the schema that is used when serializing values
    /// of the target type and that outputs a value of the target type.
    /// </param>
    public void AddDeserializer(Type targetType, Delegate deserializer)
    {
        var schema = _schemaStore.GetOrAddSchema(targetType);
        _deserializers[(schema, targetType)] = deserializer;
    }

    /// <param name="readElements">
    /// Does the same as calling the method that was provided to <see cref="AddDeserializer"/> for each element, but faster.
    /// </param>
    public void AddElementsReader<T>(ReadElements<T> readElements) where T : struct
    {
        _elementsReaders[(_schemaStore.GetOrAddSchema(typeof(T)), typeof(T))] = readElements;
    }

    public void AddNativeReaders()
    {
        // Bookmark 659516266 (native serialization)
        // For every native schema type there should be a reader defined here.
        Add(Schema.String, (Read<string?>)(static input => NativeSerializer.ReadString(input.Reader)));
        Add(Schema.Byte, (Read<byte>)(static input => NativeSerializer.ReadByte(input.Reader)));
        Add(Schema.SByte, (Read<sbyte>)(static input => NativeSerializer.ReadSByte(input.Reader)));
        Add(Schema.Short, (Read<short>)(static input => NativeSerializer.ReadShort(input.Reader)));
        Add(Schema.UShort, (Read<ushort>)(static input => NativeSerializer.ReadUShort(input.Reader)));
        Add(Schema.Int, (Read<int>)(static input => NativeSerializer.ReadInt(input.Reader)));
        Add(Schema.UInt, (Read<uint>)(static input => NativeSerializer.ReadUInt(input.Reader)));
        Add(Schema.Long, (Read<long>)(static input => NativeSerializer.ReadLong(input.Reader)));
        Add(Schema.ULong, (Read<ulong>)(static input => NativeSerializer.ReadULong(input.Reader)));
        Add(Schema.Float, (Read<float>)(static input => NativeSerializer.ReadFloat(input.Reader)));
        Add(Schema.Double, (Read<double>)(static input => NativeSerializer.ReadDouble(input.Reader)));
        Add(Schema.NullableDecimal, (Read<decimal?>)(static input => NativeSerializer.ReadNullableDecimal(input.Reader)));
        Add(Schema.WholeNumber, (Read<ulong?>)(static input => WholeNumberSerializer.Read(input.Reader)));
        Add(Schema.SignedWholeNumber, (Read<long?>)(static input => WholeNumberSerializer.ReadSigned(input.Reader)));
        Add(Schema.FractionalNumber, (Read<double?>)(static input => FractionalNumberSerializer.Read(input.Reader)));
        Add(Schema.Char, (Read<char?>)(static input => NativeSerializer.ReadNullableChar(input.Reader)));
        Add(Schema.Date, (Read<DateOnly?>)(static input => NativeSerializer.ReadNullableDateOnly(input.Reader)));
        Add(Schema.Guid, (Read<Guid?>)(static input => NativeSerializer.ReadNullableGuid(input.Reader)));

        // This is not a generic method, because the JIT compiler would have to compile it for every type each time a program starts.
        void Add(Schema sourceSchema, Delegate reader) => _deserializers[(sourceSchema, reader.GetType().GenericTypeArguments[0])] = reader;
    }
}
