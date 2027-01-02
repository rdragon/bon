# Bon compared with MessagePack for C#

[MessagePack for C#](https://github.com/Cysharp/MessagePack-CSharp) is a fast, mature and widely used binary serializer. This page compares Bon with version 4.1.2, for C# applications that exchange messages with each other or store them.

- [Which one to choose](#which-one-to-choose)
- [Overview](#overview)
- [Speed](#speed)
- [Size](#size)
- [Changing your types](#changing-your-types)
- [The layout file](#the-layout-file)
- [What Bon does not have](#what-bon-does-not-have)

## Which one to choose

Choose **Bon** if all of these apply:

- All applications that read or write the messages use C# and run on .NET 11.
- You trust the messages.
- Your types change over time, and old data has to stay readable, or you want the highest speed for collections and larger objects.
- You can keep a [layout file](layout-file.md), or your messages are large enough that it does not matter that they [contain their own layouts](self-contained-messages.md).

Choose **MessagePack** if any of these apply:

- Another language, Unity, an older version of .NET or NativeAOT is involved.
- Messages come from an untrusted source.
- You need to serialize types that you cannot change, or control how a type is written.
- The smallest messages matter more than speed.
- You want a library with a large community and integrations with other libraries.

## Overview

| | Bon | MessagePack |
| --- | --- | --- |
| Speed | Faster in most scenarios | Faster at writing very small objects, collections of small numbers and some collections of nullable numbers, and at reading classes with mostly nullable members |
| Size of small integers | Fixed: an `int` is 4 bytes | Variable: an `int` is 1 to 5 bytes |
| Structure of your types | In a layout file, or once per message | In every object: an array, or a map with names |
| Rename a member | Always safe | Safe with integer keys. With string keys the data is lost |
| Change the type of a member | Converts numbers, text, enums, dates and more | Converts an integer to any integer type that it fits in, and integers, `float` and `double` to `float` or `double`, even if digits are lost. Most other changes throw |
| Interfaces and abstract classes | `[BonDerivedType]` | `[UnionTag]` |
| Types that you do not own | Only enums | Custom formatters and surrogates |
| References and cycles | No | Opt-in |
| Private members | No | Opt-in |
| Compression | No | LZ4 and Zstandard, in separate packages |
| Asynchronous reading and writing | No | Yes |
| Untrusted messages | Basic protection, [the rest is up to you](troubleshooting.md#untrusted-messages) | The default settings are meant for it |
| Other languages | No | Yes, MessagePack is an open format |
| Target frameworks | .NET 11 | .NET Standard 2.0 and 2.1, .NET 9, 10 and 11, Unity |
| NativeAOT | No | Yes, with some restrictions |
| License | ISC | MIT |

## Speed

Bon is usually faster, and for collections of objects or numbers it is often two or more times as fast. There are two reasons. Bon writes most numbers as they are in memory, so an array of numbers can be copied as a whole. And because the structure of a type is known from the header, Bon does not have to check the type of every value that it reads.

MessagePack is faster in these cases:

- **Writing very small objects**, such as a class with five numbers. Bon is faster at reading them, except for a class with mostly nullable members, which MessagePack reads about 30% faster.
- **Writing collections of small numbers**, such as an `int[]` with only numbers below 100. The difference is small, and Bon is faster at reading them.
- **Writing some collections of nullable numbers**, such as an `int?[]` with only small numbers and almost no nulls. Bon is usually faster for other collections of nullable numbers.

For text there is little difference, except that Bon writes many short ASCII strings about 30% faster.

By default MessagePack writes `Guid` and `decimal` as text, which is slow. With its option `DotNetOptimized` it uses binary formats, and the difference with Bon becomes small for these types, except that Bon is still about 35% faster at reading `Guid`. MessagePack is then faster at reading `decimal`, and usually slightly faster at writing `DateTime`.

The numbers are in [performance.html](performance.html). GitHub shows the source of that file, so download it and open it in a browser. You can [run the benchmarks yourself](../Bon.Benchmarks/README.md#how-does-bon-compare-with-messagepack), which is better than trusting ours.

## Size

Neither is always smaller. It depends on the values:

| Values | Smaller | Why |
| --- | --- | --- |
| Small numbers in an `int`, `long` or enum | MessagePack | It uses 1 byte for a number below 128, and at most 3 bytes up to 65,535. Bon uses the full width of the type, unless the type is nullable. So for a `byte` Bon is never larger, and for a `short` only from -32 to 127. |
| Large integers, `float`, `double` | Bon | MessagePack adds 1 byte to each number for its type. |
| `DateTime` | Bon, except for whole seconds from 1970 to 2106 | Bon uses 8 bytes. MessagePack uses 6 bytes for a time in whole seconds from 1970 to 2106, such as a date, 10 for other times from 1970 to 2514, and 15 for all other times, such as `DateTime.MaxValue`. With `DotNetOptimized` it always uses 9. |
| `Guid` | Bon | MessagePack writes text by default, and 1 byte more than Bon with `DotNetOptimized`. |
| `decimal` | MessagePack, for numbers of up to 15 characters | It writes text by default, which takes 1 byte more than the number of characters. With `DotNetOptimized` it always uses 18 bytes. Bon always uses 17. |
| Text | About the same | Both use UTF-8 and a length. |

Objects with many small numbers can be twice as large in Bon. If that matters, use smaller types such as `byte` and `short`, or compress the messages.

These are the sizes with a layout file. A [self-contained message](self-contained-messages.md) also contains the layouts, which takes at least 2 bytes per member, once per message. MessagePack also needs to repeat the names of the members in every object if you use string keys.

## Changing your types

This is where the two differ most. Bon knows the exact types that a message was written with, and converts the values to the types that you have now. MessagePack only knows the kind of each value.

| Change | Bon | MessagePack |
| --- | --- | --- |
| Add a member | Keeps your default. A constructor parameter without a default value gets `default` | Keeps your default, such as the `7` in `{ get; set; } = 7`. But an `init` member that is not a constructor parameter, and a settable member of a struct without a constructor with parameters get `default`, so `0` instead of `7`. A `required` member or a constructor parameter without a default value throws |
| Remove a member, and read old data | Skipped | Skipped. It can also keep the unknown data and write it back |
| Remove a member, and read new data with old code | The same as adding a member | With string keys, or if no member has a higher integer key, it is the same as adding a member. Otherwise it often throws, see below |
| Rename a member | No effect | No effect with integer keys. With string keys the member looks like a new one |
| `int` to `long` or `double` | Converted | Converted |
| `long` to `int` | Converted. A number that is too large becomes the largest `int` | Converted. A number that is too large throws |
| `double` to `int` | Converted, fractions are cut off | Throws |
| `int` to `string`, or `string` to `int` | Converted | Throws |
| `int?` to `int` | `null` becomes `0` | `null` throws |
| `string?` to `string` | `null` stays `null` | `null` throws, if nullable reference types are enabled |
| `T[]` to `List<T>` | Converted | Converted |
| `int` to a class | Skipped, the member keeps your default | Throws |
| Read an implementation that is not listed | `null` | `null` |

So Bon reads as much as it can, and MessagePack reports that the data does not fit. Bon's way makes it easy to change a type, but a mistake can lose data without an error. Test a migration with real data before you ship it. All the rules are in [Evolving your types](evolving-types.md).

Member numbers are also more flexible in Bon. MessagePack writes a `null` for every integer key that is not used, up to the highest key, so the keys should be sequential. This has two consequences:

- If you remove a member, then old code reads a `null` for it as soon as there is a member with a higher key, also if you add that member later. That throws if the member is not nullable, such as an `int`, or a `string` in code with nullable reference types enabled. If it is nullable, it becomes `null`, also if you declared another default. So remove a member in two steps: first make it nullable in all applications, without `required`, and with a default value if it is a constructor parameter. Remove it after all of them have been updated.
- A new member needs a key that is higher than all keys that were ever used. With a lower key, old data contains a `null` for it, which also throws if the member is not nullable. Or, if it is the key of a removed member, old data contains the value of that member.

In Bon the objects do not contain the numbers, so you can choose any numbers, except those of removed members. You can reserve these with [`[BonReservedMembers]`](defining-types.md#bonreservedmembers). Only a self-contained message contains the numbers of the members, once per message, and there a number below 128 takes the least space.

Both can refuse to write a value, but for different reasons. If a member holds an instance of a derived class, and its declared type is a normal class, then Bon throws. MessagePack writes only the members of the declared class, so the others are lost. If a member that cannot be `null` according to its type, such as a `string` in code with nullable reference types enabled, is `null`, then MessagePack throws, and Bon writes the `null`.

## The layout file

Bon needs something that MessagePack does not: a [layout file](layout-file.md) that all applications share, and that you have to back up like a database. If you lose it, you cannot read your messages.

You can avoid this with [self-contained messages](self-contained-messages.md). These are larger, which hardly matters for a message with a large collection, but does for many small messages.

A MessagePack message can always be read on its own.

## What Bon does not have

- **Types that you do not own.** MessagePack supports many more library types, such as `Uri`, `Version`, `BigInteger`, `Stack<T>`, immutable collections and multidimensional arrays, and you can add your own with a formatter or surrogate. In Bon you have to store such a value in a [supported type](defining-types.md#supported-types) yourself. Only [enums](defining-types.md#enums) that you do not own are supported.
- **The offset of a `DateTimeOffset`.** Bon stores the time in UTC, and the result always has offset zero. MessagePack keeps the offset.
- **Protection against hostile messages by default.** Bon rejects large element counts and deep nesting, but you have to limit [the number of hash collisions](troubleshooting.md#limiting-collisions) and [the number of different headers](troubleshooting.md#untrusted-messages) yourself. With both libraries you have to limit the size of a message.
- **Streaming.** Bon can use a `Stream` or an `IBufferWriter<byte>`, but only synchronously and one message at a time. MessagePack can also read and write the elements of a collection one by one.
- **Integrations.** MessagePack has packages for ASP.NET Core MVC and SignalR.
- **JSON.** MessagePack can convert messages to JSON and back, with member names if you use string keys. Bon can only [describe a message as text](troubleshooting.md#inspecting-messages), without member names.
- **Maturity.** MessagePack has far more users, so more problems have been found and solved.
