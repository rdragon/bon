# Defining serializable types

Bon only serializes what you explicitly mark. This page describes the attributes, the rules for members and constructors, and the supported types.

- [The serializer context](#the-serializer-context)
- [`[BonObject]`](#bonobject)
- [`[BonMember]`](#bonmember)
- [Inherited members](#inherited-members)
- [Creating instances: setters and constructors](#creating-instances-setters-and-constructors)
- [`[BonReservedMembers]`](#bonreservedmembers)
- [Interfaces and abstract classes: `[BonDerivedType]`](#interfaces-and-abstract-classes-bonderivedtype)
- [`OnDeserialized`](#ondeserialized)
- [Enums](#enums)
- [Generic types](#generic-types)
- [Supported types](#supported-types)

## The serializer context

The source generator needs one place to put the code it generates. That place is a `partial` class (or record class) marked with `[BonSerializerContext]`:

```cs
namespace MyApp;

[BonSerializerContext]
partial class BonSerializerContext : IBonSerializerContext { }
```

- The class must be `partial`.
- The class cannot be nested in another type or have type parameters.
- Use **one context per project**. It contains every type with `[BonObject]` in the project, and the types that those refer to.
- You pass an instance to `BonSerializer.CreateAsync` or `BonSerializer.Create`, see [the layout file](layout-file.md).
- `[BonIncludeType(typeof(X))]` on the context class adds a type that the generator does not find by itself, see [below](#including-other-types-bonincludetype).
- `[BonDebugOutput("some/directory")]` on the context class writes a copy of the generated code to that directory. Useful when the IDE shows stale generated code.

### Including other types: `[BonIncludeType]`

The generator does not find a type in another project, or a closed generic type, if no `[BonObject]` type in the context's project refers to it. Name such a type on the context to include it, together with the types that it refers to:

```cs
[BonSerializerContext]
[BonIncludeType(typeof(TypeFromOtherProject))]
[BonIncludeType(typeof(Node<long>))]
partial class BonSerializerContext : IBonSerializerContext { }
```

The rules for the type itself do not change: it still needs `[BonObject]`, unless it is an [enum](#enums). A generic type needs its type arguments, so `typeof(Node<>)` is a compile error. The attribute only has an effect on a class with `[BonSerializerContext]`.

## `[BonObject]`

Put `[BonObject]` on every class, struct, record, interface, and (optionally, see [Enums](#enums)) enum that you want to serialize. The type must be `public` or `internal`.

The context only searches its own project for these types. A type in another project is included if a type of the context's project refers to it, directly or indirectly, through a serialized member or `[BonDerivedType]`, or if it is listed in a [`[BonIncludeType]`](#including-other-types-bonincludetype) attribute on the context. It needs `[BonObject]` as usual. Its serialized members must be public, and so must the constructor that Bon calls. Their setters must be public too, unless that constructor takes all serialized members (see [Creating instances](#creating-instances-setters-and-constructors)). Internal ones are enough if that project gives your project access with `[InternalsVisibleTo]`. A serialized member without access is an [error](#members-without-access).

## `[BonMember]`

`[BonMember(id)]` marks a public or internal property or field as serialized. It cannot be static, and a property needs a public or internal getter. **Members without the attribute are ignored.** (`[BonIgnore]` exists to document an ignored member explicitly, but it has no other effect, and it cannot be combined with `[BonMember]`.)

```cs
[BonObject]
class Customer
{
    [BonMember(1)] public int Id { get; set; }
    [BonMember(2)] public string? Name { get; set; }
    [BonMember(3)] public List<Address> Addresses { get; set; } = [];

    public string Display => $"{Id}: {Name}"; // not serialized
}
```

The `id` is the identity of the member, the way the name is in JSON.

- IDs must be unique within the type and from 0 up to, but not including, `int.MaxValue`. You can choose any numbers in this range. The IDs are stored in the [layout file](layout-file.md) and not in the messages, so large numbers do not make a message larger. Only a [self-contained message](self-contained-messages.md) contains the IDs of all members in its header, where an ID below 128 takes 1 byte and a larger one up to 5 bytes.
- The ID is what links data to members. **Renaming a member is free, but changing its ID is the same as deleting the member and adding a new one**, which loses the data. See [Evolving your types](evolving-types.md).
- A member that uses the `required` keyword is allowed, but data that does not contain the member can still be deserialized. Such a [missing member](evolving-types.md#added-members-keep-your-default) is not set. On a member without `[BonMember]` it is a compile error.

## Inherited members

Members with `[BonMember]` that are declared in a base class are serialized as part of the derived class:

```cs
abstract class Entity { [BonMember(1)] public int Id { get; set; } }

[BonObject]
class Product : Entity { [BonMember(2)] public string? Name { get; set; } }   // Id and Name are serialized
```

- The base class only needs `[BonObject]` if you also serialize values as the base class itself.
- A value must have exactly the declared type. If a member of type `Product` holds an instance of a class that derives from `Product`, then `Serialize` throws an `InvalidOperationException`, because the members of the derived class would be lost. To serialize different classes, declare the member as an [interface or abstract class](#interfaces-and-abstract-classes-bonderivedtype).
- A class shares its member IDs with its base classes. Using the same ID in both is a compile error, and `[BonReservedMembers]` on a base class also applies to the derived classes. Adding a member to a base class adds it to every derived class, so leave room for new IDs.
- If you override a member you do not need to repeat the attribute. If you do repeat it, the ID on the override is used. Putting `[BonIgnore]` on an override of a serialized member is a compile error.
- Hiding a serialized member with `new` is a compile error, unless the new member has the same ID. In that case only the new member is serialized. The hidden member must still be [accessible](#members-without-access).
- The [constructor with all members](#creating-instances-setters-and-constructors) needs a parameter for the inherited members as well.
- A `required` member of a base class needs `[BonMember]` as well, unless the constructor that Bon uses is marked with `[SetsRequiredMembers]`.
- If the base class is in another project, its serialized members must be public, unless that project gives your project access to its internal members with `[InternalsVisibleTo]`. A serialized member without access is an [error](#members-without-access).

### Members without access

If Bon has no access to a member with `[BonMember]`, you always get an error, so its value is never lost silently. If the member is in the same project as the context, this is a compile error. If it is in another project, the compiler usually hides the member from Bon. In that case creating the serializer throws an `InvalidOperationException`, before anything is written to the layout file. A test that creates the serializer finds these errors before your application runs.

## Creating instances: setters and constructors

During deserialization Bon needs to create the object and fill its members. It does this in one of two ways:

1. **Constructor with all members.** Bon looks for an accessible (public or internal) constructor that has exactly one parameter per serialized member (including [inherited members](#inherited-members)), with the same name and type. Parameter names are matched ignoring case (an exact match wins), so records with primary constructors work out of the box. If such a constructor exists, it is used, **even if all members have setters**. Members with the `required` keyword that are in the data are also set through their setter after the constructor has run, unless the constructor is marked with `[SetsRequiredMembers]`. This is the same as what C# requires when you call the constructor yourself.
2. **Empty constructor and setters.** Otherwise Bon needs an accessible parameterless constructor and an accessible setter (`set` or `init`) on every serialized member.

If you want a compile error when the all-members constructor does not match, set `[BonObject(RequireAllMembersConstructor = true)]`.

```cs
[BonObject]
record Point([property: BonMember(1)] int X, [property: BonMember(2)] int Y);   // constructor with all members

[BonObject]
class Settings { [BonMember(1)] public bool Enabled { get; set; } }              // empty constructor and setters
```

The `property:` target in `[property: BonMember(1)]` only works on records, where the primary constructor creates properties. The primary constructor of a plain class does not create properties, so declare them yourself and put the attribute on the property.

### Initializers of collections

Bon creates a new collection for every collection that it reads. It never fills the collection that an initializer or constructor created:

```cs
[BonMember(3)] public List<Address> Addresses { get; set; } = [];
```

This initializer also runs during deserialization. It creates an empty list, which is replaced if the data contains the member. That costs 32 bytes per object. This is usually not worth avoiding, but it can matter if you read many small objects. Then leave out the initializer:

```cs
[BonMember(3)] public required List<Address> Addresses { get; set; }
```

The difference is that the member is then `null` instead of an empty list if it is [missing from the data](evolving-types.md#added-members-keep-your-default).

## `[BonReservedMembers]`

After you remove a member you must not reuse its ID, because old data may still contain it and would end up in the new member. Reserve the ID to make that a compile error:

```cs
[BonObject]
[BonReservedMembers(3, 5)]
class Customer { ... }   // using ID 3 or 5 on a member does not compile
```

The attribute can be used on classes and structs.

## Interfaces and abstract classes: `[BonDerivedType]`

An interface or abstract class needs to list the implementations that can be serialized, each with an ID:

```cs
[BonObject]
[BonDerivedType(1, typeof(Cat))]
[BonDerivedType(2, typeof(Dog))]
interface IAnimal;

[BonObject] record Cat([property: BonMember(1)] int Age) : IAnimal;
[BonObject] class Dog : IAnimal;
```

- The implementation must be a non-abstract class or struct that implements the interface (or derives from the abstract class), and must itself have `[BonObject]`.
- `[BonDerivedType]` on a non-abstract class is a compile error.
- IDs must be unique per interface, and each implementation can only be listed once. The same ID can be used on different interfaces.
- The ID is written (as a variable-width integer) in front of every serialized value, so use small numbers.
- The type you pass to `Serialize<T>` determines how the value is written. `serializer.Serialize<IAnimal>(cat)` writes an `IAnimal` and can be read as an `IAnimal`. `serializer.Serialize(cat)` writes a `Cat`, which cannot be read as an `IAnimal`. The same applies to members: declare the member as `IAnimal`.
- Every class that you serialize as the interface or abstract class must be listed, also if it derives from a class that is already listed. Otherwise `Serialize` throws an `InvalidOperationException`.
- Reading an implementation that the reader does not know (no `[BonDerivedType]` with that ID) gives `null`.

## `OnDeserialized`

If a class or struct has an accessible (public or internal) non-static parameterless method named `OnDeserialized`, it is called right after an instance has been deserialized, whether it was created through a constructor or setters. Use it to initialize derived or non-serialized state.

The method can also be declared in a base class. It is called once per instance: if a derived class overrides or hides the method, only the method of the derived class is called, so call `base.OnDeserialized()` there if you need both.

```cs
[BonObject]
class Order
{
    [BonMember(1)] public List<Line> Lines { get; set; } = [];
    public decimal Total { get; private set; }

    public void OnDeserialized() => Total = Lines.Sum(line => line.Price);
}
```

## Enums

An enum is serialized as its underlying type. Names are not stored, so renaming members is safe, but the numeric values are what count.

An enum that is used as a member of a `[BonObject]` type is picked up automatically, and can then also be serialized on its own. Any other enum must be marked `[BonObject]`, or be listed in a [`[BonIncludeType]`](#including-other-types-bonincludetype) attribute on the context. The latter also works for enums that you do not own, for example `[BonIncludeType(typeof(DayOfWeek))]`. Otherwise `serializer.Serialize(DayOfWeek.Friday)` throws an `InvalidOperationException` saying that no schema was found.

## Generic types

Generic classes, structs, interfaces and abstract classes work, but only *closed* types that appear in at least one non-generic `[BonObject]` type, or in a [`[BonIncludeType]`](#including-other-types-bonincludetype) attribute on the context, can be serialized. If a serializable type has a member of type `Node<int>`, then `Node<int>` can be serialized, also on its own. `Node<long>` cannot, unless it appears somewhere as well. The same applies to types that are nested in a generic type, such as `Outer<int>.Color`.

The `[BonDerivedType]` attributes of a generic interface or abstract class apply to every closed form that is used, so every listed type must be assignable to all of them. For example, a class that implements `IBox<Dog>` can also be used for `IBox<IAnimal>` if the interface is declared as `IBox<out T>`:

```cs
[BonObject]
[BonDerivedType(1, typeof(IntBox))]
interface IBox<T>;

[BonObject] record IntBox([property: BonMember(1)] int Value) : IBox<int>;

[BonObject]
class Shelf
{
    [BonMember(1)] public IBox<int>? First { get; set; }
    // A member of type IBox<string> does not compile, because IntBox does not implement it.
}
```

## Supported types

| Category | Types |
| --- | --- |
| Basic | `string`, `bool`, `char`, `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `decimal` |
| Library | `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `ValueTuple<T1,T2>`, `ValueTuple<T1,T2,T3>` |
| Collections | `T[]` (also jagged, but not multidimensional), `List<T>`, `IList<T>`, `IReadOnlyList<T>`, `ICollection<T>`, `IReadOnlyCollection<T>`, `IEnumerable<T>`, `HashSet<T>`, `ISet<T>`, `IReadOnlySet<T>`, `Dictionary<TKey,TValue>`, `IDictionary<TKey,TValue>`, `IReadOnlyDictionary<TKey,TValue>` |
| Your types | Classes, structs, records, interfaces and abstract classes marked `[BonObject]`; enums |

Nullable versions of all value types (`int?`, `Guid?`, `(int, int)?`, ...) and nullable reference types are supported. All collections are stored the same way, so changing a `List<T>` into a `T[]` or `HashSet<T>` is a compatible change. How the types are laid out in a message is described in [the BON format](format.md).

A `HashSet<T>` or `Dictionary<TKey,TValue>` always gets the default comparer when it is deserialized. A custom comparer, such as `StringComparer.OrdinalIgnoreCase`, is not stored. If a message contains the same element more than once, a set keeps only one of them.

Anything else (for example `SortedSet<T>`, `Uri`, `Version`, `object`, or types from libraries) is not supported. There is no hook for custom serialization. A common workaround is to store the value in a supported form, for example a `Uri` as `string`, and convert in a non-serialized property.
