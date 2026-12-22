# Evolving your types

Data that you serialized with an old version of your types can be read by a new version, and the other way around. This page lists which changes are safe and what happens to data that does not fit.

The principles:

- Members are matched by **ID**, not by name.
- Types are matched by their **structure**, not by their name. A message written as `Person` can be read as `Customer` if the member IDs and types line up.
- Reading does not fail because of a difference between the message and your type. Whatever cannot be mapped is dropped, and whatever is missing becomes `default`. The one exception: if the key type of a dictionary changes into an incompatible type, the keys become `null` and reading throws a `DeserializationFailedException`.
- This relies on the [layout file](layout-file.md), which remembers the old structures. Never lose it.

## Changes to classes and structs

| Change | Result |
| --- | --- |
| Add a member (new ID) | Old data: the member is `default` (see below). |
| Remove a member | The data of that member in old messages is skipped. In new messages the member no longer exists, so older code sees `default`. |
| Move a member to a base class or back | No effect, if the ID stays the same. |
| Rename a member or the type | No effect. Names are not stored. |
| Move a member or change the order of declarations | No effect. Members are ordered by ID. |
| Change the **ID** of a member | The same as removing a member and adding a new one. Data is lost. Do not do this. |
| Reuse the ID of a removed member | Old data ends up in the new member. Prevent this with [`[BonReservedMembers]`](defining-types.md#bonreservedmembers). |
| Change the type of a member | See [below](#changing-the-type-of-a-member). |
| Change a class into a struct or the other way around | Supported. A `null` class becomes a struct with `default` members. |
| Add or remove an implementation of an interface or abstract class | See [interfaces](#interfaces-and-abstract-classes). |

### Added members are `default`

A member that does not occur in the data is set to `default(T)`: `0`, `false`, or `null`. This also holds when the member has a property initializer or a default parameter value, **and it also holds for non-nullable reference types**:

```cs
[BonObject]
class Settings
{
    [BonMember(1)] public int Version { get; set; }
    [BonMember(2)] public List<string> Tags { get; set; } = [];   // null when reading data from before member 2 existed!
}
```

Either make such members nullable, or repair them in [`OnDeserialized`](defining-types.md#ondeserialized):

```cs
public void OnDeserialized() => Tags ??= [];
```

## Changing the type of a member

When the type in the message differs from the type of the member, Bon converts the value:

| From | To | Result |
| --- | --- | --- |
| Any number | Any number | A C# [unchecked cast](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/numeric-conversions). `300` to `byte` is `44`, `3.9` to `int` is `3`. |
| Number | `string` | Formatted with the invariant culture: `3.7` is `"3.7"`. |
| `string` | Number | Parsed with the invariant culture, leading and trailing white space is allowed. If it cannot be parsed the result is `0` (or `null` for nullable targets). Strings are parsed as the target kind: `"3.7"` to `double` is `3.7`, but `"3.7"` to `int` is `0`, because `3.7` is not an integer. |
| `bool` | Number | `false` is `0`, `true` is `1`. |
| Number | `bool` | `0` is `false`, any other integer is `true`. A fraction is truncated first, so `0.9` is `false`. |
| `bool` | `string` | `"0"` or `"1"`. |
| `string` | `bool` | Via the number in the string: `"1"` is `true`, `"0"` is `false`. `"true"` and `"false"` are not recognized and give `false`. |
| Enum | Other enum, number | The underlying number is converted like any other number. |
| Number or numeric `string` | enum | The number is the enum value. Enum names are not parsed: `"Tue"` gives value `0`. |
| Number | Date or time | The number of ticks (or days for `DateOnly`), see [the format](format.md#dates-and-times). A number that is not a valid date or time becomes `default`. |
| Nullable | Non-nullable | `null` becomes `default`. |
| Non-nullable | Nullable | The value is kept. |
| Collection of `A` | Collection of `B` | Every element is converted with these rules. |
| Tuple | Tuple | Every item is converted with these rules. |
| Class or struct | Class or struct | Members are matched by ID, see above. A member of a type that cannot be converted becomes `default`. |
| `List<T>`, `T[]`, `IEnumerable<T>`, ... | each other | Always compatible. |
| `Dictionary<K,V>` | `(K, V)[]` or a list of those, and back | Compatible, because a dictionary is stored as an array of key/value tuples. |

Everything else is **incompatible** and results in `default` for that value, without an exception. For example a class cannot be read as an `int`, an `int` cannot be read as a class, and a dictionary cannot be read from a plain number.

This makes conversions lenient on purpose, but it also means that you can lose data silently. Test a migration with real data before you ship it.

### Numbers use unchecked casts

`int` to `byte` wraps around, and a `double` that does not fit an `int` gives an arbitrary value. Bon does not throw on overflow. If a value can really exceed the new type, widen the type instead of narrowing it.

## Interfaces and abstract classes

Implementations are matched by the ID of their `[BonInclude]` attribute.

- You can add implementations. Old messages never contain them.
- You can remove an implementation. Reading a message with the removed implementation gives `null`. The same happens when old code reads a message with an implementation it does not know.
- Do not change the ID of an implementation, and do not reuse the ID of a removed implementation for something else.
- You cannot change a member from a concrete class to an interface (or back). Value and type no longer match and the result is `null`.

## A checklist before you ship a change

- Did you only add members with new IDs, or remove members and reserve their IDs?
- Did no existing ID change meaning?
- Are the new members usable when they are `default`, or fixed up in `OnDeserialized`?
- Are type changes conversions from the table above, with values that fit?
