namespace Bon.Serializer.Deserialization;

// See bookmark 831853187 for all places where a record is serialized/deserialized.
internal sealed class RecordDeserializer(
     DeserializerStore deserializerStore,
     SkipperStore skipperStore) : IUseReflection
{
    private const byte NULL = NativeSerializer.NULL;

    /// <summary>
    /// Contains for each record a factory method that creates a deserializer for that record.
    /// 
    /// The deserializer method accepts an array of functions.
    /// Half of the functions are skippers. These skip members of the source schema that are not present in the target schema,
    /// or that have a type that cannot be converted to the type of the target member.
    /// 
    /// The other half are reader factories. For every member of the target schema there is one reader factory.
    /// It produces a reader that reads the member from the input stream and transforms it to the target type.
    /// The factory is null when the source schema does not contain a member that corresponds to the target schema member,
    /// or when the type of that member cannot be converted.
    /// The member is then not set.
    /// 
    /// The reason for using factories instead of readers directly is that schemas can be recursive.
    /// </summary>
    public Dictionary<Type, Delegate> ReaderFactories { get; } = [];

    /// <summary>
    /// Returns a method that reads binary data formatted according to the source schema and outputs a value of the target type.
    /// </summary>
    public Read<T?>? TryCreateDeserializer<T>(Schema sourceSchema, Schema? targetSchema)
    {
        if (!sourceSchema.IsRecord || targetSchema?.IsRecord != true)
        {
            return null;
        }

        var deserializer = CreateDeserializerNow<T>(sourceSchema, targetSchema);

        if (sourceSchema.IsNullable)
        {
            return (BonInput input) =>
            {
                return input.Reader.ReadByte() == NULL ? default : deserializer(input);
            };
        }

        return deserializer;
    }

    private Read<T> CreateDeserializerNow<T>(Schema sourceSchema, Schema targetSchema)
    {
        var index = 0;
        var arguments = new object?[targetSchema.Members.Count * 2 + 1];
        var sourceMembers = new MemberCollection(sourceSchema.Members);
        var nonNullableTargetType = typeof(T).UnwrapNullable(out _);

        foreach (var targetMember in targetSchema.Members)
        {
            var targetMemberType = deserializerStore.MemberTypes[(nonNullableTargetType, targetMember.Id)];
            arguments[index++] = GetSkipper(sourceMembers, targetMember.Id - 1); // Bookmark 541895765
            arguments[index++] = GetReaderFactory(sourceMembers, targetMember, targetMemberType);
        }

        arguments[index] = GetSkipper(sourceMembers, int.MaxValue);

        return (Read<T>)ReaderFactories[typeof(T)].Method.InvokeUnwrapped(null, arguments)!;
    }

    private Action<BonInput>? GetSkipper(MemberCollection sourceMembers, int maxId)
    {
        return CombineSkippers(sourceMembers.PopAllUpTo(maxId).Select(GetSkipper).ToArray());
    }

    private Action<BonInput> GetSkipper(SchemaMember sourceMember) => skipperStore.GetSkipper(sourceMember.Schema);

    private static Action<BonInput>? CombineSkippers(Action<BonInput>[] skippers)
    {
        if (skippers.Length == 0)
        {
            return null;
        }

        var skip1 = skippers[0];

        if (skippers.Length == 1)
        {
            return skip1;
        }

        var skip2 = skippers[1];

        if (skippers.Length == 2)
        {
            return (BonInput input) =>
            {
                skip1(input);
                skip2(input);
            };
        }

        var skip3 = skippers[2];

        if (skippers.Length == 3)
        {
            return (BonInput input) =>
            {
                skip1(input);
                skip2(input);
                skip3(input);
            };
        }

        // Bookmark 563732229
        return (BonInput input) =>
        {
            for (int i = 0; i < skippers.Length; i++)
            {
                skippers[i](input);
            }
        };
    }

    private Func<Delegate>? GetReaderFactory(MemberCollection sourceMembers, SchemaMember targetMember, Type targetMemberType)
    {
        // An incompatible member is not popped, so the next skipper skips it.
        if (sourceMembers.TryPeekMember(targetMember.Id) is not SchemaMember sourceMember ||
            !IsCompatible(sourceMember.Schema, targetMember.Schema, targetMemberType))
        {
            return null;
        }

        sourceMembers.Pop();

        return () => deserializerStore.GetDeserializer(sourceMember.Schema, targetMemberType);
    }

    /// <summary>
    /// Returns whether data with the source schema can be converted to the target type.
    /// If not, then the deserializer for the target type would skip the data and return the default value.
    /// This method does not create that deserializer, because schemas can be recursive.
    /// </summary>
    private static bool IsCompatible(Schema sourceSchema, Schema targetSchema, Type targetType)
    {
        // A dictionary has an array schema, but it can only be read from an array of key/value tuples.
        if (targetType.TryGetTypeArgumentsOfDictionary() is not null)
        {
            return sourceSchema.IsArray && sourceSchema.SchemaArguments[0].IsTuple2;
        }

        // A Guid is native, but it can only be converted to and from a string or bytes.
        if (targetType == typeof(Guid) || targetType == typeof(Guid?))
        {
            return sourceSchema.SchemaType is SchemaType.Guid or SchemaType.String || sourceSchema.Equals(Schema.ByteArray);
        }

        if (sourceSchema.SchemaType == SchemaType.Guid)
        {
            return targetType == typeof(string) || targetSchema.IsArray;
        }

        return
            sourceSchema.IsNative && targetSchema.IsNative ||
            sourceSchema.IsArray && targetSchema.IsArray ||
            sourceSchema.IsTuple2 && targetSchema.IsTuple2 ||
            sourceSchema.IsTuple3 && targetSchema.IsTuple3 ||
            sourceSchema.IsRecord && targetSchema.IsRecord ||
            sourceSchema.IsUnion && targetSchema.IsUnion;
    }

    public sealed class MemberCollection(IReadOnlyList<SchemaMember> members)
    {
        private int _index;

        public IEnumerable<SchemaMember> PopAllUpTo(int id)
        {
            while (_index < members.Count)
            {
                var member = members[_index];

                if (member.Id > id)
                {
                    yield break;
                }

                yield return member;
                _index++;
            }
        }

        public SchemaMember? TryPeekMember(int id) =>
            _index < members.Count && members[_index].Id == id ? members[_index] : null;

        public void Pop() => _index++;
    }
}
