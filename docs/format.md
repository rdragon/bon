# The BON format

This page specifies the binary format that `BonSerializer` writes. You do not need it to use Bon. It is useful if you want to understand the message sizes, debug a message by hand, or write a reader in another language.

A **message** consists of a **header** followed by a **body**. The header says how to read the body. The body contains almost only raw values.

```
message = header + body
header  = schema | self_contained_header
```

Multi-byte numbers are little-endian. All examples are real output of the serializer.

## Header

The header is a single *schema*, unless the message is [self-contained](#self-contained-messages):

```
schema = schema_type + [schema_arguments] + [layout_id]
```

| Part | Description |
| --- | --- |
| `schema_type` | One byte, see the table below. |
| `schema_arguments` | Only for `Array` (1 schema), `Tuple2` / `NullableTuple2` (2 schemas) and `Tuple3` / `NullableTuple3` (3 schemas). |
| `layout_id` | Only for `Record`, `NullableRecord` and `Union`. A [variable-width integer](#variable-width-integers) with the ID of a layout in the [layout file](layout-file.md). The layout lists the members of the type and their schemas. |

Schemas can be nested through their schema arguments, up to 100 levels deep. Deeper headers are rejected.

Examples (a `Person` class with one `int` member `Age` has layout 1):

| Value | Header | Meaning |
| --- | --- | --- |
| `Person` | `02 01` | `NullableRecord`, layout 1 |
| `Person[]` | `13 02 01` | `Array` of `NullableRecord` layout 1 |
| `(int, int)` | `14 09 09` | `Tuple2` of `Int`, `Int` |
| `string` | `04` | `String` |

### Schema types

| Code | Name | Used for | Body size |
| --- | --- | --- | --- |
| 1 | `Record` | Non-nullable struct, implementation of an interface or abstract class | sum of the members |
| 2 | `NullableRecord` | Class, nullable struct | 1 + sum of the members, or 1 if null |
| 3 | `Union` | Interface, abstract class | ID + implementation, see [below](#interfaces-and-abstract-classes) |
| 4 | `String` | `string` | 1 if null, otherwise 1 + length prefix + UTF-8 bytes |
| 5 | `Byte` | `byte`, `bool` | 1 |
| 6 | `SByte` | `sbyte` | 1 |
| 7 | `Short` | `short` | 2 |
| 8 | `UShort` | `ushort` | 2 |
| 9 | `Int` | `int` | 4 |
| 10 | `UInt` | `uint` | 4 |
| 11 | `Long` | `long`, `DateTime`, `DateTimeOffset`, `TimeSpan`, `TimeOnly` | 8 |
| 12 | `ULong` | `ulong` | 8 |
| 13 | `Float` | `float` | 4 |
| 14 | `Double` | `double` | 8 |
| 15 | `NullableDecimal` | `decimal`, `decimal?` | 1 if null, otherwise 17 |
| 16 | `WholeNumber` | `byte?`, `ushort?`, `uint?`, `ulong?`, `bool?` | 1, 2, 3, 5 or 9 |
| 17 | `SignedWholeNumber` | `sbyte?`, `short?`, `int?`, `long?`, `DateTime?`, `DateTimeOffset?`, `TimeSpan?`, `TimeOnly?` | 1, 2, 3, 5 or 9 |
| 18 | `FractionalNumber` | `float?`, `double?` | 1, 5 or 9 |
| 19 | `Array` | arrays, lists, dictionaries and the other collection types | see [below](#arrays-and-dictionaries) |
| 20 / 21 | `Tuple2` / `NullableTuple2` | `(T1, T2)` / `(T1, T2)?`, `KeyValuePair<T1, T2>` / `KeyValuePair<T1, T2>?` | |
| 22 / 23 | `Tuple3` / `NullableTuple3` | `(T1, T2, T3)` / `(T1, T2, T3)?` | |
| 24 | `Char` | `char`, `char?` | 1, 2 or 3 |
| 25 | `Date` | `DateOnly`, `DateOnly?` | 1, 2, 3 or 5 |
| 26 | `Guid` | `Guid`, `Guid?` | 1 if null, otherwise 17 |

On this page and the internals pages, a **record** is a value with schema type `Record` or `NullableRecord`: any class or struct marked with `[BonObject]`, not only a C# `record`. A **union** is a value with schema type `Union`: an interface or abstract class.

Enums use the schema type of their underlying type. A nullable enum uses the nullable variant of that type.

So a schema is not a C# type. It only says how the bytes of the body must be read. Many types share a schema, and the same type can be written with different schemas, for example when [top-level numbers are shrunk](#top-level-numbers-are-shrunk) or after a member [changed its type](evolving-types.md#changing-the-type-of-a-member). The deserializer converts from the schema in the message to the type you ask for.

### Self-contained messages

A serializer [without a layout file](self-contained-messages.md) includes the layouts in the header:

```
self_contained_header = 00 + length + schema + layout*
layout                = member_count + member*
member                = member_id + schema
```

- `00` is not a schema type, so the first byte tells both kinds of headers apart.
- `length` is the number of bytes of the schema and the layouts together, at most 1,048,576. All numbers are [variable-width integers](#variable-width-integers).
- The layouts have the IDs 1, 2, 3, ... in the order in which they are written. This is the order in which they are first referred to, starting at the schema. The IDs only have a meaning inside the message.
- Members are written as in the [layout file](#the-layout-file).
- A chain of records (`Record`) that each only contain the next one can have at most 10 records. The implementations of a union are also records of this type. Messages with longer chains are not written and are rejected when reading, because such records do not add any bytes to the body.
- A schema that does not refer to any layout, such as that of an `int[]`, is written as a normal header.

Example: `new Person { Age = 42 }` is

```
00 05                 self-contained, 5 bytes follow
02 01                 NullableRecord, layout 1
01                    layout 1 has 1 member
01 09                 member ID 1, schema Int
FE 2A 00 00 00        body
```

The body is the same as in any other message.

### Top-level numbers are shrunk

When the value you serialize is a `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long` or `ulong` (not a member of a class), the serializer picks the smallest schema type the value fits in. The unsigned types choose from `Byte`, `UShort`, `UInt` and `ULong`. The signed types choose from `SByte`, `Byte`, `Short`, `Int` and `Long`, so `Serialize(40000)` writes an `Int` and not a `UShort`. An `sbyte` is always written as `SByte`. For example `Serialize(42)` writes `05 2A` (`Byte`, value 42) and `Serialize(-1)` writes `06 FF` (`SByte`). This is safe because all numeric types are [interchangeable](evolving-types.md#changing-the-type-of-a-member) when reading.

## Body

The schema determines how the body is read. The body contains no type information, member IDs or delimiters.

### Null and not-null markers

| Byte | Meaning |
| --- | --- |
| `FF` | `null` |
| `FE` | Not null. Written before the contents of classes, nullable structs, strings, nullable tuples and nullable decimals. |

A null value of any type that can be null takes one byte.

### Classes and structs

A class or nullable struct starts with `FE`, followed by its members in order of ascending member ID, or is the single byte `FF` if it is null. A non-nullable struct omits the `FE`.

The members are written one after the other. Nothing separates them and the member count is not stored, because the layout of the header already contains all of that.

A type without any serializable member is stored as if it had one member, a null `string` (`FF`).

Example: `new Person { Age = 42 }` is `02 01` (header) + `FE 2A 00 00 00` (body).

### Interfaces and abstract classes

A union starts with the ID from the `[BonDerivedType]` attribute of the implementation, as a [variable-width integer](#variable-width-integers) (`FF` for `null`). Then the members of the implementation follow, **without** the `FE` marker.

Example: a `Cat` with `Age = 3` serialized as `IAnimal` where `Cat` has ID 1: `03 03` (`Union`, layout 3) + `01` (ID) + `03 00 00 00` (`Age`).

### Arrays and dictionaries

An array starts with the number of elements as a variable-width integer (`FF` if the array is `null`), followed by the elements.

- All collection types (`T[]`, `List<T>`, `IEnumerable<T>`, ...) have the same format.
- A `byte[]` is an array of `Byte`. A `Guid` has its own schema type, but its body is that of a `byte[]` with 16 elements. With the option `WriteGuidAsByteArray` the schema is also that of a `byte[]`.
- A dictionary is an array of `Tuple2` with the key and the value.

Example: `new Dictionary<int, int> { [1] = 2 }` is `13 14 09 09` (header) + `01` (count) + `01 00 00 00 02 00 00 00` (body).

### Tuples

A `ValueTuple` is written like a struct: the items one after the other. A nullable tuple starts with `FE` (or is `FF`). A `KeyValuePair<K, V>` is written like a `(K, V)`.

### Numbers

| Type | Format |
| --- | --- |
| `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong` | Little-endian, same size as in memory. These are not written as variable-width integers because that would slow down (de)serialization. |
| `bool` | One byte, `00` or `01`. |
| `byte?`, `ushort?`, `uint?`, `ulong?`, `bool?` | Unsigned [variable-width integer](#variable-width-integers). `null` is `FF`. |
| `char`, `char?` | The character code (a UTF-16 code unit) as an unsigned variable-width integer. `null` is `FF`. |
| `sbyte?`, `short?`, `int?`, `long?` | Signed variable-width integer, see below. |
| `float`, `double` | 4 and 8 bytes. |
| `float?`, `double?` | `FF` for null, `00` for positive zero, otherwise `FD` + 4 bytes (`float?`) or `FC` + 8 bytes (`double?`). |
| `decimal`, `decimal?` | `FF` for null, otherwise `FE` + 16 bytes (as written by `BinaryWriter.Write(decimal)`). A non-nullable `decimal` also uses the `FE` marker, so it takes 17 bytes. |

### Variable-width integers

An unsigned variable-width integer (`WholeNumber` in the code) takes 1, 2, 3, 5 or 9 bytes. The first byte determines the length:

| Format | Number range |
| ------ | ------------ |
| `0xxxxxxx` | 0 – 127 |
| `10xxxxxx B` | 128 – 16,383 |
| `110xxxxx BB` | 16,384 – 2,097,151 |
| `1110xxxx BBBB` | 2,097,152 – 2^36 − 1 |
| `11110000 BBBBBBBB` | 2^36 – 2^64 − 1 |

`B` is a byte and `x` are bits of the number. The `x`s in the first byte are the most significant bits. The `B` bytes contain the remaining bits, in little-endian order. For example, `127` is `7F` and `256` is `81 00`. The byte `FF` stands for `null` (for types that can be null).

Compared to the 7-bit encoding used by protobuf and `BinaryWriter`, the steps are coarser, but the first byte tells how many bytes follow, which makes reading faster.

A **signed** variable-width integer is first converted to an unsigned number with [ZigZag encoding](https://protobuf.dev/programming-guides/encoding/) and then written as above. This keeps negative numbers small. Plain two's complement would make every negative number 9 bytes long.

Integers that are used by the format itself (element counts, layout IDs, member IDs, union IDs) are written the same way, as `int`. Negative values are legal but take 5 bytes.

### Strings

A `string` is written as `FF` for `null`, otherwise as `FE` followed by the length of the UTF-8 encoding and the bytes. This is the format of `BinaryWriter.Write(string)`, where the length is a 7-bit encoded integer. Example: `"hi"` is `04` + `FE 02 68 69`.

### Dates and times

| Type | Format |
| --- | --- |
| `DateTime` | `long` with the number of UTC ticks. A `Local` value is converted to UTC and an `Unspecified` value is taken to be UTC. The result of deserialization always has kind `Utc`. |
| `DateTimeOffset` | `long` with the number of UTC ticks. The offset is not stored. |
| `TimeSpan`, `TimeOnly` | `long` with the number of ticks. |
| `DateOnly`, `DateOnly?` | The day number (the number of days since 0001-01-01) as an unsigned [variable-width integer](#variable-width-integers). `null` is `FF`. Dates before the year 5742 take at most 3 bytes. |

The nullable variants of the other types use the signed variable-width integer.

## The layout file

The header normally only contains layout IDs. The *layouts* that these IDs refer to are stored in the layout file, see [the layout file](layout-file.md) for how it is used. Its format is an append-only sequence of entries:

```
entry  = timestamp + layout_id + member_count + member*
member = member_id + schema
```

- `timestamp` is a variable-width integer. The first layout of every batch that is appended contains the UTC time in ticks, the other layouts of the batch contain `FF`. The timestamp is informational.
- `layout_id`, `member_count` and `member_id` are variable-width integers. Layout IDs are consecutive and start at 1.
- `schema` has the same format as in the message header. Custom types refer to another layout by ID, which is how recursive types are stored.
- For a union, the members are the implementations: `member_id` is the ID from `[BonDerivedType]`.
- A layout does not contain a schema type. That is already in the header (or in the `schema` of the member that refers to the layout). So a struct and its nullable variant (`Record` and `NullableRecord`) share one layout.

Two types with the same structure (the same member IDs with the same types) share a layout. Names are never stored.

The layout file of the quick start is 13 bytes long:

```
F0 82E6772A725EDF08   timestamp (9 bytes)
01                    layout 1
01                    1 member
01 09                 member ID 1, schema Int
```
