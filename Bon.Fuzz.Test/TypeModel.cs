using System.Collections.Concurrent;

namespace Bon.Fuzz.Test;

internal enum TypeKind { Scalar, Object, Union, Collection, Tuple }

/// <summary>
/// Describes types by reflection. This does not use any code of Bon, except for the attributes.
/// </summary>
internal static class TypeModel
{
    private static readonly ConcurrentDictionary<Type, ObjectModel> _objects = new();
    private static readonly ConcurrentDictionary<Type, SortedDictionary<int, Type>> _implementations = new();

    public static ObjectModel GetObject(Type type) => _objects.GetOrAdd(type, static type => new ObjectModel(type));

    /// <summary>
    /// Forgets all types, so that their assembly can be unloaded.
    /// </summary>
    public static void Clear()
    {
        _objects.Clear();
        _implementations.Clear();
    }

    public static TypeKind GetKind(Type type) =>
        IsRandomType(type) && !type.IsEnum ? (type.IsInterface ? TypeKind.Union : TypeKind.Object) :
        GetElementType(type) is not null ? TypeKind.Collection :
        IsTuple(type) ? TypeKind.Tuple :
        TypeKind.Scalar;

    private static bool IsRandomType(Type type) => type.Namespace is "A" or "B" && !type.IsArray;

    public static bool IsSet(Type type) => type.Name is "HashSet`1" or "ISet`1" or "IReadOnlySet`1";

    public static bool IsDictionary(Type type) => type.Name is "Dictionary`2" or "IDictionary`2" or "IReadOnlyDictionary`2";

    /// <summary>
    /// Whether the type is a tuple or the element of a dictionary. These are interchangeable.
    /// </summary>
    public static bool IsTuple(Type type) => type.Name is "ValueTuple`2" or "ValueTuple`3" or "KeyValuePair`2";

    public static Type? GetElementType(Type type) =>
        type.IsArray ? type.GetElementType() :
        !type.IsGenericType || type.IsValueType || IsRandomType(type) ? null :
        IsDictionary(type) ? typeof(KeyValuePair<,>).MakeGenericType(type.GetGenericArguments()) :
        type.GetGenericArguments()[0];

    public static (Type Type, object? Value)[] GetItems(Type tupleType, object? tuple)
    {
        var isPair = tupleType.Name == "KeyValuePair`2";

        return [.. tupleType.GetGenericArguments().Select((type, i) => (type,
            tuple is null ? null :
            isPair ? tupleType.GetProperty(i == 0 ? "Key" : "Value")!.GetValue(tuple) :
            tupleType.GetField($"Item{i + 1}")!.GetValue(tuple)))];
    }

    /// <summary>
    /// Returns the implementations of an interface by ID.
    /// </summary>
    public static SortedDictionary<int, Type> GetImplementations(Type type) =>
        _implementations.GetOrAdd(type, static type => new(type.GetCustomAttributesData()
            .Where(attribute => attribute.AttributeType == typeof(BonDerivedTypeAttribute))
            .ToDictionary(attribute => (int)attribute.ConstructorArguments[0].Value!, attribute => (Type)attribute.ConstructorArguments[1].Value!)));

    public static string GetName(Type type) =>
        type.IsArray ? GetName(type.GetElementType()!) + "[]" :
        (IsRandomType(type) ? type.Namespace + "." : "") + type.Name.Split('`')[0] +
        (type.IsGenericType ? $"<{string.Join(", ", type.GetGenericArguments().Select(GetName))}>" : "");
}

/// <summary>
/// The members of a class or struct in order of ID, and how to create an instance.
/// </summary>
internal sealed class ObjectModel
{
    private readonly Type _type;
    private readonly ConstructorInfo? _constructor;

    /// <summary>
    /// The index in <see cref="Members"/> for each parameter of the constructor.
    /// </summary>
    private readonly int[] _memberIndices;

    public MemberModel[] Members { get; }

    public ObjectModel(Type type)
    {
        _type = type;
        Members = [.. type.GetMembers(BindingFlags.Public | BindingFlags.Instance)
            .Where(member => member.IsDefined(typeof(BonMemberAttribute)))
            .Select(member => new MemberModel(member))
            .OrderBy(member => member.Id)];
        _constructor = type.GetConstructors().FirstOrDefault(constructor =>
            constructor.GetParameters().Length == Members.Length &&
            constructor.GetParameters().All(parameter => Members.Any(member => IsParameterOf(member, parameter))));
        _memberIndices = [.. (_constructor?.GetParameters() ?? [])
            .Select(parameter => Array.FindIndex(Members, member => IsParameterOf(member, parameter)))];
    }

    private static bool IsParameterOf(MemberModel member, ParameterInfo parameter) =>
        member.Name.Equals(parameter.Name, StringComparison.OrdinalIgnoreCase);

    private bool HasConstructorWithMembers => _constructor is not null && Members.Length > 0;

    /// <param name="values">The values of the members in order of ID.</param>
    public object Create(object?[] values)
    {
        if (HasConstructorWithMembers)
        {
            return _constructor!.Invoke([.. _memberIndices.Select(index => values[index])]);
        }

        var result = Activator.CreateInstance(_type)!;

        for (var i = 0; i < values.Length; i++)
        {
            Members[i].Set(result, values[i]);
        }

        return result;
    }

    /// <summary>
    /// Returns the value that a member keeps if it is missing in the message.
    /// </summary>
    public object? GetDefault(MemberModel member) =>
        !HasConstructorWithMembers ? member.Get(Activator.CreateInstance(_type)!) :
        member.Type.IsValueType ? Activator.CreateInstance(member.Type) :
        null;
}

internal sealed class MemberModel(MemberInfo member)
{
    public int Id { get; } = (int)member.GetCustomAttributesData()
        .First(attribute => attribute.AttributeType == typeof(BonMemberAttribute)).ConstructorArguments[0].Value!;

    public string Name => member.Name;

    public Type Type { get; } = member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member).FieldType;

    public object? Get(object instance) =>
        member is PropertyInfo property ? property.GetValue(instance) : ((FieldInfo)member).GetValue(instance);

    public void Set(object instance, object? value)
    {
        if (member is PropertyInfo property)
        {
            property.SetValue(instance, value);
        }
        else
        {
            ((FieldInfo)member).SetValue(instance, value);
        }
    }
}
