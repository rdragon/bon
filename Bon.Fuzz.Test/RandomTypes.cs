namespace Bon.Fuzz.Test;

/// <summary>
/// Creates the C# code of random types. Every type has two versions, in the namespaces A and B. Version B is a changed copy of
/// version A: members are added, removed, moved and get another type, classes become structs, and so on.
/// The same seed always gives the same code.
/// </summary>
internal sealed class RandomTypes
{
    private const int TypeCount = 40;
    private const int UnionCount = 6;
    private const int EnumCount = 6;

    private static readonly string[] Integers = ["byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong"];

    private static readonly string[] OtherScalars =
        ["bool", "char", "float", "double", "decimal", "Guid", "DateTime", "DateTimeOffset", "DateOnly", "TimeOnly", "TimeSpan"];

    private static readonly Dictionary<string, string[]> WiderIntegers = new()
    {
        ["byte"] = ["short", "ushort", "int", "uint", "long", "ulong"],
        ["sbyte"] = ["short", "int", "long"],
        ["short"] = ["int", "long"],
        ["ushort"] = ["int", "uint", "long", "ulong"],
        ["int"] = ["long"],
        ["uint"] = ["long", "ulong"],
    };

    private static readonly string[] Sequences =
    [
        "{0}[]", "List<{0}>", "IList<{0}>", "IReadOnlyList<{0}>", "ICollection<{0}>", "IReadOnlyCollection<{0}>", "IEnumerable<{0}>",
    ];

    private static readonly string[] Sets = ["HashSet<{0}>", "ISet<{0}>", "IReadOnlySet<{0}>"];

    private static readonly string[] Dictionaries = ["Dictionary<{0}, {1}>", "IDictionary<{0}, {1}>", "IReadOnlyDictionary<{0}, {1}>"];

    private static readonly RandomType String = new ScalarType("string");

    private readonly Random _random;
    private readonly string[] _enumTypes;

    private RandomTypes(int seed)
    {
        _random = new Random(seed);
        _enumTypes = [.. Enumerable.Range(0, EnumCount).Select(_ => Pick(Integers))];
    }

    /// <summary>
    /// Returns code that declares the types, a serializer context "Main.Context", and a class "Main.Pairs" with a <see cref="TypePair"/> for
    /// every type and for many collections and tuples.
    /// </summary>
    public static string CreateCode(int seed) => new RandomTypes(seed).CreateCode();

    private string CreateCode()
    {
        var oldTypes = Enumerable.Range(0, TypeCount).Select(CreateType).ToArray();
        var newTypes = oldTypes.Select(ChangeType).ToArray();
        var oldUnions = Enumerable.Range(0, UnionCount).Select(_ => CreateUnion()).ToArray();
        var newUnions = oldUnions.Select(ChangeUnion).ToArray();

        return $$"""
            #nullable enable
            using System;
            using System.Collections.Generic;
            using Bon.Fuzz.Test;
            using Bon.Serializer;

            {{Declare("A", oldTypes, oldUnions)}}
            {{Declare("B", newTypes, newUnions)}}

            namespace Main
            {
                [BonSerializerContext]
                public partial class Context : IBonSerializerContext { }

                public static class Pairs
                {
                    public static readonly TypePair[] All =
                    [
                        {{string.Join(",\n            ", CreatePairs().Distinct())}}
                    ];
                }
            }
            """;
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

    private bool Chance(double probability) => _random.NextDouble() < probability;

    private string PickSequence() => Pick(Sequences);

    private string PickSet() => Pick(Sets);

    // -- Creating types

    private Declaration CreateType(int index)
    {
        var count = Pick([0, 1, 1, 2, 3, 4, 5, 6, 8, 12, 20]);
        var ids = Enumerable.Range(0, Chance(0.2) ? 300 : 25).OrderBy(_ => _random.Next()).Take(count);
        var members = ids.Select(id => new Member(id, CreateMemberType(index, 0))).ToList();
        var isRecursive = Chance(0.15);

        if (isRecursive)
        {
            RandomType self = new ObjectType(index, IsNullable: true);
            members.Add(new Member(400, Chance(0.5) ? self : new CollectionType("List<{0}>", self)));
        }

        return new Declaration(members, IsStruct: !isRecursive && Chance(0.35), isRecursive);
    }

    /// <param name="index">Only types with a smaller index are used. This prevents structs that contain themselves.</param>
    private RandomType CreateMemberType(int index, int depth) => (depth > 2 ? 0 : _random.Next(100)) switch
    {
        < 42 => CreateScalar(),
        < 62 => new CollectionType(PickSequence(), CreateMemberType(index, depth + 1)),
        < 66 => new CollectionType(PickSet(), CreateKey()),
        < 73 => new DictionaryType(Pick(Dictionaries), CreateKey(), CreateMemberType(index, depth + 1)),
        < 81 => CreateTuple(index, depth),
        < 85 => new GenericType(CreateMemberType(index, depth + 1)),
        < 92 when index >= TypeCount / 2 => new UnionType(_random.Next(UnionCount)),
        _ when index > 0 => new ObjectType(_random.Next(index), Chance(0.4)),
        _ => CreateScalar(),
    };

    private RandomType CreateTuple(int index, int depth)
    {
        var tuple = CreateTuple([.. Enumerable.Range(0, Pick([2, 3])).Select(_ => CreateMemberType(index, depth + 1))]);

        return Chance(0.3) ? new NullableType(tuple) : tuple;
    }

    /// <summary>
    /// Returns a tuple, or sometimes a KeyValuePair if there are two items. These are interchangeable.
    /// </summary>
    private TupleType CreateTuple(RandomType[] items) => new(items, IsKeyValuePair: items.Length == 2 && Chance(0.4));

    private RandomType CreateScalar()
    {
        if (Chance(0.18))
        {
            return String;
        }

        var name = _random.Next(10) switch { < 5 => Pick(Integers), < 9 => Pick(OtherScalars), _ => $"E{_random.Next(EnumCount)}" };

        return Chance(0.35) ? new NullableType(new ScalarType(name)) : new ScalarType(name);
    }

    /// <summary>
    /// Creates a type for the elements of a set and the keys of a dictionary.
    /// </summary>
    private RandomType CreateKey() => _random.Next(10) switch
    {
        < 4 => new ScalarType(Pick(Integers)),
        < 6 => String,
        < 7 => new ScalarType($"E{_random.Next(EnumCount)}"),
        < 9 => new ScalarType(Pick(["Guid", "DateOnly", "char", "DateTime", "decimal", "TimeSpan", "bool"])),
        _ => CreateTuple([new ScalarType(Pick(Integers)), String]),
    };

    /// <summary>
    /// Returns the implementations by ID. They have a low index, so that they do not contain unions, which could make them recursive.
    /// </summary>
    private Dictionary<int, int> CreateUnion()
    {
        var types = Enumerable.Range(0, TypeCount / 2).OrderBy(_ => _random.Next()).Take(1 + _random.Next(5));
        var firstId = Chance(0.2) ? 200 : _random.Next(4);

        return types.Select((type, i) => (Id: firstId + 2 * i, type)).ToDictionary(x => x.Id, x => x.type);
    }

    // -- Changing types

    private Declaration ChangeType(Declaration type, int index)
    {
        if (Chance(0.2))
        {
            return type;
        }

        var members = new List<Member>();

        foreach (var member in type.Members)
        {
            var isSelf = type.IsRecursive && member.Id == 400;

            switch (isSelf ? 99 : _random.Next(100))
            {
                case < 17: break;
                case < 21: members.Add(member with { Type = GetIncompatibleType(member.Type) }); break;
                case < 65: members.Add(member with { Type = Change(member.Type) }); break;
                default: members.Add(member); break;
            }
        }

        if (Chance(0.1) && !type.IsRecursive)
        {
            // Everything before the last member has to be skipped.
            members = [.. members.OrderBy(member => member.Id).TakeLast(1)];
        }

        for (var i = _random.Next(3); i > 0; i--)
        {
            members.Add(new Member(500 + i, CreateMemberType(index, 0)));
        }

        return new Declaration(members, type.IsRecursive ? type.IsStruct : type.IsStruct ^ Chance(0.2), type.IsRecursive);
    }

    private static RandomType GetIncompatibleType(RandomType type) =>
        type is ScalarType or NullableType { Type: ScalarType } ?
            // Not a collection, because a Guid can be read as one.
            new GenericType(new ScalarType("int")) :
            new ScalarType("int");

    /// <summary>
    /// Returns a type to which the values can be converted.
    /// </summary>
    /// <param name="isKey">Whether different values must stay different.</param>
    private RandomType Change(RandomType type, bool isKey = false)
    {
        switch (type)
        {
            case ScalarType { Name: "string" }:
                return type;

            case ScalarType scalar:
                var changed = Chance(0.35) ? ChangeScalar(scalar.Name, isKey) : scalar;
                return !isKey && changed != String && Chance(0.2) ? new NullableType(changed) : changed;

            case NullableType nullable:
                var inner = Change(nullable.Type, isKey);
                return inner is NullableType || inner == String || Chance(0.15) ? inner : new NullableType(inner);

            case CollectionType collection when Sets.Contains(collection.Format):
                return new CollectionType(Chance(0.4) ? Pick([.. Sets, .. Sequences]) : collection.Format, Change(collection.Element, isKey: true));

            case CollectionType collection:
                return new CollectionType(Chance(0.4) ? PickSequence() : collection.Format, Change(collection.Element));

            // A list can contain a null key, which cannot be read as a dictionary.
            case DictionaryType dictionary when dictionary.Key != String && Chance(0.25):
                return new CollectionType(PickSequence(), CreateTuple([Change(dictionary.Key, isKey: true), Change(dictionary.Value)]));

            case DictionaryType dictionary:
                return new DictionaryType(Pick(Dictionaries), Change(dictionary.Key, isKey: true), Change(dictionary.Value));

            case TupleType tuple:
                var newTuple = CreateTuple([.. tuple.Items.Select(item => Change(item, isKey))]);
                return !isKey && Chance(0.15) ? new NullableType(newTuple) : newTuple;

            case GenericType generic:
                return new GenericType(Change(generic.Argument));

            case ObjectType obj:
                return obj with { IsNullable = Chance(0.4) };

            default:
                return type;
        }
    }

    private RandomType ChangeScalar(string name, bool isKey)
    {
        var isEnum = name[0] == 'E';

        if (!isKey && (isEnum || Integers.Contains(name)))
        {
            return Chance(0.3) ? String : new ScalarType(Pick(Integers));
        }

        return new ScalarType(
            isEnum ? _enumTypes[int.Parse(name[1..])] :
            WiderIntegers.TryGetValue(name, out var wider) ? Pick(wider) :
            name == "float" ? "double" :
            name == "DateTime" && !isKey ? "DateTimeOffset" :
            name);
    }

    private Dictionary<int, int> ChangeUnion(Dictionary<int, int> union)
    {
        var result = new Dictionary<int, int>(union);

        if (result.Count > 1 && Chance(0.4))
        {
            result.Remove(result.Keys.First());
        }

        if (Chance(0.4) && _random.Next(TypeCount / 2) is var type && !result.ContainsValue(type))
        {
            result.Add(333, type);
        }

        return result;
    }

    // -- Declaring types

    private string Declare(string version, Declaration[] types, Dictionary<int, int>[] unions)
    {
        var code = new StringBuilder($"namespace {version}\n{{\n");

        for (var i = 0; i < EnumCount; i++)
        {
            code.AppendLine($"[BonObject] public enum E{i} : {_enumTypes[i]} {{ X = 0, Y = 1, Z = 100 }}");
        }

        code.AppendLine("[BonObject] public sealed record G<T>([property: BonMember(1)] T Item, [property: BonMember(2)] List<T> Items);");

        for (var i = 0; i < unions.Length; i++)
        {
            var attributes = unions[i].Select(pair => $"[BonDerivedType({pair.Key}, typeof(T{pair.Value}))] ");
            code.AppendLine($"[BonObject] {string.Concat(attributes)}public interface U{i} {{ }}");
        }

        for (var i = 0; i < types.Length; i++)
        {
            var interfaces = Enumerable.Range(0, unions.Length).Where(j => unions[j].ContainsValue(i)).Select(j => $"U{j}");
            code.AppendLine(Declare(version, i, types[i], [.. interfaces]));
        }

        return code.Append('}').ToString();
    }

    private string Declare(string version, int index, Declaration type, string[] interfaces)
    {
        var name = $"T{index}";
        var kind = type.IsStruct ? "struct" : "class";
        var members = type.Members.OrderBy(_ => _random.Next()).Select(x => (x.Id, x.Type, TypeName: x.Type.GetName(version))).ToArray();
        // A record with only itself as parameter is not allowed, because that is the copy constructor.
        var style = members.Length == 0 || (members.Length == 1 && type.IsRecursive) ? "set" : Pick(["record", "set", "set", "init", "field", "constructor"]);

        if (style == "record")
        {
            var parameters = string.Join(", ", members.Select(x => $"[property: BonMember({x.Id})] {x.TypeName} M{x.Id}"));
            return $"[BonObject] public {(type.IsStruct ? "readonly" : "sealed")} record {kind} {name}({parameters}){Inherit(interfaces)};";
        }

        var ownMembers = new StringBuilder();
        var inheritedMembers = new StringBuilder();

        foreach (var (id, memberType, typeName) in members)
        {
            var initializer = !type.IsStruct && Chance(0.4) ? GetInitializer(memberType) : "";
            var declaration = style switch
            {
                "set" => $"{{ get; set; }}{initializer}",
                "init" => $"{{ get; init; }}{initializer}",
                "field" => initializer == "" ? ";" : initializer.TrimStart(),
                _ => "{ get; }",
            };
            var isInherited = style == "set" && !type.IsStruct && Chance(0.25);
            (isInherited ? inheritedMembers : ownMembers).AppendLine($"    [BonMember({id})] public {typeName} M{id} {declaration}");
        }

        if (style == "constructor")
        {
            var parameters = string.Join(", ", members.Select(x => $"{x.TypeName} m{x.Id}"));
            ownMembers.AppendLine($"    public {name}({parameters}) {{ {string.Concat(members.Select(x => $"M{x.Id} = m{x.Id}; "))}}}");
        }

        var baseClass = inheritedMembers.Length == 0 ? "" : $"public abstract class Base{index}\n{{\n{inheritedMembers}}}\n";
        string[] parents = baseClass == "" ? interfaces : [$"Base{index}", .. interfaces];

        return $"{baseClass}[BonObject] public {(type.IsStruct ? "" : "sealed ")}{kind} {name}{Inherit(parents)}\n{{\n{ownMembers}}}";
    }

    private static string Inherit(string[] parents) => parents.Length == 0 ? "" : $" : {string.Join(", ", parents)}";

    private static string GetInitializer(RandomType type) => type switch
    {
        ScalarType { Name: "int" } => " = 7;",
        ScalarType { Name: "string" } => " = \"default\";",
        CollectionType { Format: "List<{0}>" } => " = [];",
        _ => "",
    };

    // -- Top-level types

    private IEnumerable<string> CreatePairs()
    {
        for (var i = 0; i < TypeCount; i++)
        {
            var type = new ObjectType(i, IsNullable: false);
            yield return Pair(type, type);

            RandomType container = _random.Next(5) switch
            {
                0 => new CollectionType(PickSequence(), type),
                1 => new DictionaryType(Dictionaries[0], CreateKey(), type),
                2 => CreateTuple([type, String]),
                3 => type with { IsNullable = true },
                _ => new GenericType(new ScalarType("int")),
            };

            if (container is not GenericType)
            {
                yield return Pair(container, container);
            }
        }

        for (var i = 0; i < UnionCount; i++)
        {
            yield return Pair(new UnionType(i), new UnionType(i));
            yield return Pair(new CollectionType(PickSequence(), new UnionType(i)), new CollectionType(PickSequence(), new UnionType(i)));
        }

        foreach (var name in (string[])[.. Integers, .. OtherScalars, "E0", "E1"])
        {
            var type = new ScalarType(name);
            var nullable = new NullableType(type);
            var newType = new ScalarType(Integers.Contains(name) || name[0] == 'E' ? Pick(Integers) : name);
            var newKey = new ScalarType(WiderIntegers.TryGetValue(name, out var wider) ? wider[^1] : name);

            // All of them would take too much time, because the JIT compiler has to compile a lot of code for each pair.
            yield return _random.Next(8) switch
            {
                0 => Pair(type, newType),
                1 => Pair(nullable, new NullableType(newType)),
                2 => Pair(new CollectionType(PickSequence(), type), new CollectionType(PickSequence(), newType)),
                3 => Pair(new CollectionType(PickSequence(), type), new CollectionType(PickSequence(), nullable)),
                4 => Pair(new CollectionType(PickSequence(), nullable), new CollectionType(PickSequence(), nullable)),
                5 => Pair(new CollectionType(PickSet(), type), new CollectionType(PickSet(), type)),
                6 => Pair(new DictionaryType(Dictionaries[0], type, String), new DictionaryType(Dictionaries[0], newKey, String)),
                _ => Pair(CreateTuple([type, nullable]), CreateTuple([nullable, newType])),
            };
        }

        yield return Pair(String, String);
        yield return Pair(new CollectionType(PickSequence(), String), new CollectionType(PickSequence(), String));
    }

    private static string Pair(RandomType oldType, RandomType newType) => $"new TypePair<{oldType.GetName("A")}, {newType.GetName("B")}>()";

    // -- The model of a type

    private sealed record Declaration(IReadOnlyList<Member> Members, bool IsStruct, bool IsRecursive);

    private sealed record Member(int Id, RandomType Type);

    private abstract record RandomType
    {
        /// <param name="version">The namespace of the version.</param>
        public abstract string GetName(string version);
    }

    private sealed record ScalarType(string Name) : RandomType
    {
        public override string GetName(string version) => Name[0] == 'E' ? $"{version}.{Name}" : Name;
    }

    private sealed record NullableType(RandomType Type) : RandomType
    {
        public override string GetName(string version) => Type.GetName(version) + "?";
    }

    private sealed record CollectionType(string Format, RandomType Element) : RandomType
    {
        public override string GetName(string version) => string.Format(Format, Element.GetName(version));
    }

    private sealed record DictionaryType(string Format, RandomType Key, RandomType Value) : RandomType
    {
        public override string GetName(string version) => string.Format(Format, Key.GetName(version), Value.GetName(version));
    }

    private sealed record TupleType(RandomType[] Items, bool IsKeyValuePair = false) : RandomType
    {
        public override string GetName(string version)
        {
            var items = string.Join(", ", Items.Select(item => item.GetName(version)));

            return IsKeyValuePair ? $"KeyValuePair<{items}>" : $"({items})";
        }
    }

    private sealed record GenericType(RandomType Argument) : RandomType
    {
        public override string GetName(string version) => $"{version}.G<{Argument.GetName(version)}>";
    }

    private sealed record UnionType(int Index) : RandomType
    {
        public override string GetName(string version) => $"{version}.U{Index}";
    }

    private sealed record ObjectType(int Index, bool IsNullable) : RandomType
    {
        public override string GetName(string version) => $"{version}.T{Index}{(IsNullable ? "?" : "")}";
    }
}
