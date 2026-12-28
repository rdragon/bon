using System.Runtime.CompilerServices;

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

    public void AddReaderFactory(Type type, Delegate factory) => _recordDeserializer.ReaderFactories[type] = factory;

    public void AddNativeReaders()
    {
        // Bookmark 659516266 (native serialization)
        // For every native schema type there should be a reader defined here.
        AddNativeReader(Schema.String, static input => NativeSerializer.ReadString(input.Reader));
        AddNumberReader(Schema.Byte, static input => NativeSerializer.ReadByte(input.Reader));
        AddNumberReader(Schema.SByte, static input => NativeSerializer.ReadSByte(input.Reader));
        AddNumberReader(Schema.Short, static input => NativeSerializer.ReadShort(input.Reader));
        AddNumberReader(Schema.UShort, static input => NativeSerializer.ReadUShort(input.Reader));
        AddNumberReader(Schema.Int, static input => NativeSerializer.ReadInt(input.Reader));
        AddNumberReader(Schema.UInt, static input => NativeSerializer.ReadUInt(input.Reader));
        AddNumberReader(Schema.Long, static input => NativeSerializer.ReadLong(input.Reader));
        AddNumberReader(Schema.ULong, static input => NativeSerializer.ReadULong(input.Reader));
        AddNumberReader(Schema.Float, static input => NativeSerializer.ReadFloat(input.Reader));
        AddNumberReader(Schema.Double, static input => NativeSerializer.ReadDouble(input.Reader));
        AddNativeReader(Schema.NullableDecimal, static input => NativeSerializer.ReadNullableDecimal(input.Reader));
        AddNativeReader(Schema.WholeNumber, static input => WholeNumberSerializer.Read(input.Reader));
        AddNativeReader(Schema.SignedWholeNumber, static input => WholeNumberSerializer.ReadSigned(input.Reader));
        AddNativeReader(Schema.FractionalNumber, static input => FractionalNumberSerializer.Read(input.Reader));
        AddNativeReader(Schema.Char, static input => NativeSerializer.ReadNullableChar(input.Reader));
        AddNativeReader(Schema.Date, static input => NativeSerializer.ReadNullableDateOnly(input.Reader));
        AddNativeReader(Schema.Guid, static input => NativeSerializer.ReadNullableGuid(input.Reader));

        _skipperStore.NativeSkippers[SchemaType.String] = static input => NativeSerializer.SkipString(input.Reader);
    }

    /// <summary>
    /// Adds a reader for numbers that have the same bytes in the message as in memory, so that a collection of them can be read all at once.
    /// </summary>
    private void AddNumberReader<T>(Schema sourceSchema, Read<T> reader) where T : unmanaged, INumber<T>
    {
        AddNativeReader(sourceSchema, reader);
        _skipperStore.NumberSizes[sourceSchema.SchemaType] = Unsafe.SizeOf<T>();
        _elementsReaders[(sourceSchema, typeof(T))] = CreateNumbersReader<T>();
    }

    private static ReadElements<T> CreateNumbersReader<T>() where T : unmanaged =>
        static (input, elements) => input.Reader.ReadNumbers(elements);

    private void AddNativeReader<T>(Schema sourceSchema, Read<T> reader)
    {
        _deserializers[(sourceSchema, typeof(T))] = reader;
        _skipperStore.NativeSkippers[sourceSchema.SchemaType] = SkipValue;

        void SkipValue(BonInput input) => reader(input);
    }
}
