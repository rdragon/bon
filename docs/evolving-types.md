# Evolving your types

Data that you serialized with an old version of your types can be read by a new version, and the other way around. This page lists which changes are safe and what happens to data that does not fit.

The principles:

- Members are matched by **ID**, not by name.
- Types are matched by their **structure**, not by their name. A message written as `Person` can be read as `Customer` if the member IDs and types line up.
- Reading does not fail because of a difference between the message and your type. Whatever cannot be mapped is dropped, and a member without usable data [keeps your default](#added-members-keep-your-default). The one exception: if the key type of a dictionary changes into an incompatible type, the keys become `null` and reading throws a `DeserializationFailedException`. The same happens for a `null` in a `(K, V)?[]` that is read as a dictionary, if `default(K)` is `null`.
- This relies on the [layout file](layout-file.md), which remembers the old structures. Never lose it. [Self-contained messages](self-contained-messages.md) contain their own structure and do not need it.

## Changes to classes and structs

| Change | Result |
| --- | --- |
| Add a member (new ID) | Old data: the member keeps your default (see below). |
| Remove a member | The data of that member in old messages is skipped. In new messages the member no longer exists, so older code sees its default. |
| Move a member to a base class or back | No effect, if the ID stays the same. |
| Rename a member or the type | No effect. Names are not stored. |
| Move a member or change the order of declarations | No effect. Members are ordered by ID. |
| Change the **ID** of a member | The same as removing a member and adding a new one. Data is lost. Do not do this. |
| Reuse the ID of a removed member | Old data ends up in the new member. Prevent this with [`[BonReservedMembers]`](defining-types.md#bonreservedmembers). |
| Change the type of a member | See [below](#changing-the-type-of-a-member). |
| Change a class into a struct or the other way around | Supported. A `null` class becomes a struct with `default` members. |
| Add or remove an implementation of an interface or abstract class | See [interfaces](#interfaces-and-abstract-classes). |

### Added members keep your default

A member that does not occur in the data is never set. The same holds for a member that occurs with an [incompatible type](#incompatible-types). It has the value that the constructor and the initializers give it.

```cs
[BonObject]
class Settings
{
    [BonMember(1)] public int Version { get; set; }
    [BonMember(2)] public List<string> Tags { get; set; } = [];   // [] when the data does not contain member 2
}

[BonObject]
record Options(
    [property: BonMember(1)] int Version,
    [property: BonMember(2)] bool Enabled = true,               // true when the data does not contain member 2
    [property: BonMember(3)] List<string> Tags = null!);        // null when the data does not contain member 3
```

- If the type is created with a [constructor that has all members](defining-types.md#creating-instances-setters-and-constructors), the parameter gets its default value. Without a default value it gets `default(T)`: `0`, `false`, or `null`, also for non-nullable reference types.
- Otherwise the member keeps the value that the parameterless constructor and the initializers give it.
- This also holds for `required` and `init` members. Their setter is not called when the data does not contain them.

This only applies to members that are missing or have an incompatible type. A `null` that is stored in the data is read as `null`. If a member needs another value, make it nullable or repair it in [`OnDeserialized`](defining-types.md#ondeserialized):

```cs
public void OnDeserialized() => Tags ??= [];
```

## Changing the type of a member

When the type in the message differs from the type of the member, Bon converts the value:

| From | To | Result |
| --- | --- | --- |
| Any number | Any number | The closest value that fits. `300` to `byte` is `255`, `-1` to `uint` is `0`, `3.9` to `int` is `3`. See [below](#numbers-are-limited-to-the-range-of-the-new-type). |
| Number | `string` | Formatted with the invariant culture: `3.7` is `"3.7"`. |
| `string` | Number | Parsed with the invariant culture, leading and trailing white space is allowed. If it cannot be parsed the result is `0` (or `null` for nullable targets). The number is then converted like any other number: `"3.7"` to `int` is `3` and `"300"` to `byte` is `255`. An exponent is allowed, as in `"1E+20"`. Thousands separators are not accepted: `"1,000"` and `"1,5"` are `0`. |
| `bool` | Number | `false` is `0`, `true` is `1`. |
| Number | `bool` | `0` is `false`, everything else is `true`, including `NaN`. |
| `bool` | `string` | `"0"` or `"1"`. |
| `string` | `bool` | `"true"` and `"false"` are recognized in any casing. A number is converted like any other number: `"0"` is `false`, `"1"` and any other number is `true`. Any other text gives `false` (or `null` for nullable targets). |
| Enum | Other enum, number, `string` | The underlying number is converted like any other number. So `DayOfWeek.Tuesday` becomes the string `"2"`. |
| Number | Enum | The number is the enum value. |
| `string` | Enum | The name of a value, in any casing: `"Tuesday"` is `DayOfWeek.Tuesday`. Names can be combined if the enum has the `[Flags]` attribute, as in `"Read, Write"`. A string with a number is converted like that number: `"2"` is also `DayOfWeek.Tuesday`. Any other text, such as `"Tue"` or `"Monday, Tuesday"`, gives value `0` (or `null` for nullable targets). |
| `string` | Date or time | A string with a number is converted like that number, so `"2024"` is 2024 ticks (or days for `DateOnly`) and not a year. A string with a date or time in one of the [supported formats](#dates-and-times-as-text), such as `"2024-01-02T14:30:00Z"`, is parsed. Any other text gives `default` (or `null` for nullable targets). |
| Number | Date or time | The number of ticks (or days for `DateOnly`), see [the format](format.md#dates-and-times). For `DateOnly`, a number that is too large to be a number of days is a number of ticks, see [below](#dates). A number that is not a valid date or time becomes `default`. For `TimeSpan` every number of ticks is valid, so a number that is too large or too small becomes `TimeSpan.MaxValue` or `TimeSpan.MinValue`. |
| `DateOnly` | `string` | The date, as in `"2024-01-02"`. |
| Date or time | Number, `string`, other date or time | Except for a `DateOnly` that becomes a `string`, the number of ticks (or days for `DateOnly`) is converted like any other number. So a `DateTime` becomes a `string` with the number of ticks, because the data does not tell it apart from a number. That string can be read as a `DateTime` again. Converting between `DateOnly` and `DateTime` or `DateTimeOffset` keeps the date, see [below](#dates). |
| `char` | `string`, and back | The text is kept: `'A'` becomes `"A"`, and `"A"` becomes `'A'`. A string that is not exactly one `char` long, such as `""` or `"65"`, becomes `'\0'` (or `null` for nullable targets). Half of a surrogate pair is lost when the `string` is serialized again, because UTF-8 cannot represent it: it becomes `'\uFFFD'`. |
| `char` | Number, `bool`, enum, date or time, and back | The character code is converted like any other number: `'A'` becomes `65`, and `65` becomes `'A'`. |
| `Guid` | `string`, and back | The usual text: `"01020304-0506-0708-090a-0b0c0d0e0fff"`. Every format that `Guid.Parse` accepts can be read. Any other text gives `Guid.Empty` (or `null` for nullable targets). |
| `byte[]` or another collection of `byte` | `Guid`, and back | The 16 bytes of the `Guid`. If there are not exactly 16 bytes the result is `Guid.Empty` (or `null` for nullable targets). A `Guid` can also be read as a collection of another type, such as `List<int>`. Every byte is then converted to that type. The other way around is not possible: only a collection of `byte` can be read as a `Guid`. A `byte[]` that contains a `Guid` is not converted to a `string`. |
| Nullable | Non-nullable | `null` becomes `default`. |
| Non-nullable | Nullable | The value is kept. |
| Collection of `A` | Collection of `B` | Every element is converted with these rules. If the target is a set, elements that are or become the same are stored once. |
| Dictionary | Dictionary | Every key and value is converted with these rules. If several keys become the same key, the last one wins. For example, `300` and `400` both become `255` as a `byte`. |
| Tuple | Tuple | Every item is converted with these rules. A `KeyValuePair<K,V>` is the same as a `(K, V)`. |
| Class or struct | Class or struct | Members are matched by ID, see above. A member with an [incompatible type](#incompatible-types) keeps your default. |
| `List<T>`, `T[]`, `IEnumerable<T>`, ... | each other | Always compatible. |
| `Dictionary<K,V>` | `(K, V)[]` or a list of those, and back | Compatible, because a dictionary is stored as an array of key/value tuples. `(K, V)?[]` also works. A `null` in it becomes an entry with the default key and value. |

### Incompatible types

Everything else is **incompatible**. For example a class cannot be read as an `int`, an `int` cannot be read as a class, and a dictionary cannot be read from a plain number. The data is skipped, without an exception:

- A member is not set, as if it were missing from the data. It [keeps your default](#added-members-keep-your-default).
- Anything else, such as an element of a collection, an item of a tuple or the result of `Deserialize` itself, becomes `default`.

This is about types, not about values. If the types are compatible but a value cannot be converted, such as the string `"abc"` to an `int`, the member is set to the result in the table above.

This makes conversions lenient on purpose, but it also means that you can lose data silently. Test a migration with real data before you ship it.

### Numbers are limited to the range of the new type

A number that is too large or too small becomes the largest or smallest value of the new type. Bon does not throw on overflow. Fractions are cut off when the new type is an integer. Integers and `decimal` cannot represent `NaN`, so it becomes `default`: `null` for nullable targets and `0` otherwise. A `double` that is too large for a `float` becomes infinity. If a value can really exceed the new type, widen the type instead of narrowing it.

A `double` or `float` that is read as a `decimal` keeps its binary value, to 28 digits, just like a cast in C#, so `19.99` becomes `19.989999999999998436805981328`. Round it if you need the short form.

### Dates

A `DateOnly` is stored as a number of days, and a `DateTime` or `DateTimeOffset` as a number of ticks. When one is read as the other, the date is kept. This is the date in UTC, because that is how a `DateTime` is stored. A `DateOnly` becomes midnight UTC.

A number that is read as a `DateTime` or `DateTimeOffset` is always a number of ticks.

A number that is read as a `DateOnly` is a number of days up to 3,652,058 (the day number of `DateOnly.MaxValue`), and a number of ticks above that. The size decides, because the data does not always tell whether a number was a `DateTime`. This has two consequences:

- A `DateTime` in the first 0.37 seconds of the year 1 becomes another date when it is read as a `DateOnly`, except `DateTime.MinValue`.
- A number that is slightly too large to be a day number becomes `0001-01-01`, because it is a small number of ticks.

### Dates and times as text

A `string` that does not contain a number can be read as a date or time if it has one of these formats. Parts between brackets are optional.

| Type | Format | Examples |
| --- | --- | --- |
| `DateTime`, `DateTimeOffset`, `DateOnly` | ISO 8601: `yyyy-MM-dd[Thh:mm[:ss[.fffffff]][offset]]`, with a `T` or a space before the time. The offset is `Z` or for example `+02:00`. | `"2024-01-02"`, `"2024-01-02 14:30"`, `"2024-01-02T14:30:00+02:00"` |
| `TimeOnly` | `hh:mm[:ss[.fffffff]]` | `"14:30"`, `"14:30:05.5"` |
| `TimeSpan` | `[-][d.]hh:mm[:ss[.fffffff]]` | `"14:30"`, `"-1.02:03:04"` |

- A `DateTime` or `DateTimeOffset` is in UTC. Text without an offset is taken to be UTC. If the result is before the year 1 or after the year 9999 in UTC, it becomes `MinValue` or `MaxValue`. So `"9999-12-31T23:59:59-05:00"` is `DateTime.MaxValue`.
- A `DateOnly` is the date as written, so `"2024-01-02T00:00:00+02:00"` is January 2.
- The hours cannot be more than 23. So midnight at the end of January 2 is `"2024-01-03T00:00"`, because `"2024-01-02T24:00"` is not supported.
- For a `TimeSpan`, write 30 hours as `"1.06:00:00"`, because `"30:00:00"` is not supported.
- Text with more days than fit in a `TimeSpan` (about 10.6 million) gives `default` (or `null` for nullable targets), and not `TimeSpan.MaxValue` or `TimeSpan.MinValue`.
- Any other format, such as `"01/02/2024"`, is not supported, because its meaning is not always clear.

## Interfaces and abstract classes

Implementations are matched by the ID of their `[BonDerivedType]` attribute.

- You can add implementations. Old messages never contain them.
- You can remove an implementation. Reading a message with the removed implementation gives `null`. The same happens when old code reads a message with an implementation it does not know.
- Do not change the ID of an implementation, and do not reuse the ID of a removed implementation for something else.
- You cannot change a member from a concrete class to an interface (or back). These types are [incompatible](#incompatible-types).

## A checklist before you ship a change

- Did you only add members with new IDs, or remove members and reserve their IDs?
- Did no existing ID change meaning?
- Are the new members usable with their default values, or fixed up in `OnDeserialized`?
- Are type changes conversions from the table above, with values that fit?
