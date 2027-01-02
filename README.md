# Bon

A fast binary serializer for C#, for types that change over time.

- **Fast.** The (de)serialization code is generated at compile time by a source generator, and most numbers are written as they are in memory.
- **Versioning built in.** Add, remove and rename members, or change their types, and old data can still be read by new code and the other way around.
- **No overhead per object for names or types.** An object is written as its values, without member names, member types or member IDs.
- **Simple model.** You mark types and members with attributes and give each member a number.

## Quick start

1. Add the `Bon` NuGet package to your project.

2. Mark the types you want to serialize. Give every member you want to keep a unique number:

   ```cs
   using Bon.Serializer;

   [BonObject]
   class Person
   {
       [BonMember(1)]
       public int Age { get; set; }
   }
   ```

3. Add an empty partial class. The source generator puts its code in this class:

   ```cs
   [BonSerializerContext]
   partial class BonSerializerContext : IBonSerializerContext { }
   ```

4. Create a serializer and use it:

   ```cs
   BonSerializer serializer = await BonSerializer.CreateAsync(new BonSerializerContext(), new FileSystemLayoutFile());
   byte[] bytes = serializer.Serialize(new Person { Age = 42 });
   Person? person = serializer.Deserialize<Person>(bytes);
   Console.WriteLine(person?.Age); // 42
   ```

   You can also use a `Stream`, write to an `IBufferWriter<byte>` such as a `PipeWriter`, or read from a `ReadOnlyMemory<byte>` if the message is a part of a larger array.

   Reading is fastest from a `byte[]` or `ReadOnlyMemory<byte>`. If you already have the bytes of a single message, do not wrap them in `new MemoryStream(bytes)`: Bon cannot access the array behind such a stream, which can make reading a small message a few times as slow.

   Create the serializer once and reuse it. It is the only part that is asynchronous, because it loads the layout file.

   If you do not want to keep a layout file, use `BonSerializer.Create(new BonSerializerContext())`. The messages are then larger, see [Self-contained messages](https://github.com/rdragon/bon/blob/main/docs/self-contained-messages.md).

This example is available as the [Bon.Example](https://github.com/rdragon/bon/tree/main/Bon.Example) project. After running it you will find a small file named `layouts` in the working directory. That is the layout file, explained next.

## How it works

A message consists of a **header** and a **body**. The body contains the raw values. The header is a few bytes long (2 bytes for `Person`) and says how to read the body.

To keep the header small, Bon does not store the structure of your types in the message. It stores it once, in the **layout file** (the `layouts` file above), and the header only refers to it by number. Every time you start a serializer, Bon compares your types to the contents of the file and appends the structures that are new. The file only grows. Types are identified by their member IDs and member types, never by their names.

This has one major consequence: **the layout file is part of your data.** Without it, messages that contain your own types cannot be read. Keep it somewhere safe, and share it between all applications that exchange messages. `FileSystemLayoutFile` stores it in a file on disk, `AzureLayoutFile` (in the `Bon.Azure` package) in Azure Blob Storage, and you can implement `ILayoutFile` for something else. See [The layout file](https://github.com/rdragon/bon/blob/main/docs/layout-file.md).

If you do not want this, create the serializer without a layout file. Every message then starts with the layouts that it needs, so it can always be read, but it is larger. See [Self-contained messages](https://github.com/rdragon/bon/blob/main/docs/self-contained-messages.md).

Typical sizes of values in the body (more in [The BON format](https://github.com/rdragon/bon/blob/main/docs/format.md)):

| Type | Bytes |
| --- | --- |
| `byte`, `short`, `int`, `long`, `float`, `double`, ... | As in memory: 1, 2, 4, 8, 4, 8 |
| `int?`, `long?`, ... | 1, 2, 3, 5 or 9 (variable width), `null` takes 1 |
| `string` | 1 + length prefix + UTF-8 bytes |
| Class (`Person`) | 1 + the size of its members, or 1 when `null` |
| Struct, `(int, int)` | The sum of its members |
| `Person[]` | Length prefix (1 byte for fewer than 128 items) + the items |

## Evolving your types

Members are identified by their ID, so you can:

- add a member (old data gives the default that you declared) or remove a member (its data is skipped),
- rename members and types freely,
- change the type of a member. Numbers, strings, enums and bools convert into each other. Collections are converted element by element and classes member by member. A member with an incompatible type keeps the default that you declared,
- change nullability, or turn a `List<T>` into a `T[]`.

Never change the ID of a member, and never reuse the ID of a removed member. Use `[BonReservedMembers(3)]` to reserve it. The details, including the conversion rules and a checklist, are in [Evolving your types](https://github.com/rdragon/bon/blob/main/docs/evolving-types.md).

## Supported types

- `string`, `bool`, `char`, all integer types, `float`, `double`, `decimal`
- `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `ValueTuple<T1,T2>`, `ValueTuple<T1,T2,T3>`, `KeyValuePair<TKey,TValue>`
- `T[]`, `List<T>`, `HashSet<T>`, `Dictionary<TKey, TValue>` and their interfaces (`IList<T>`, `IReadOnlyList<T>`, `IEnumerable<T>`, `ISet<T>`, `IReadOnlySet<T>`, `IDictionary<,>`, ...)
- Enums
- Your own classes, structs, records, interfaces and abstract classes marked with `[BonObject]`

Interfaces and abstract classes list their implementations:

```cs
[BonObject]
[BonDerivedType(1, typeof(Cat))]
[BonDerivedType(2, typeof(Dog))]
interface IAnimal;

[BonObject] record Cat([property: BonMember(1)] int Age) : IAnimal;
[BonObject] class Dog : IAnimal;
```

See [Defining serializable types](https://github.com/rdragon/bon/blob/main/docs/defining-types.md) for all attributes, the rules for constructors and setters, `OnDeserialized`, and generic classes.

## Documentation

| Page | Contents |
| --- | --- |
| [Defining serializable types](https://github.com/rdragon/bon/blob/main/docs/defining-types.md) | The attributes, how instances are created, interfaces, enums, supported types |
| [The layout file](https://github.com/rdragon/bon/blob/main/docs/layout-file.md) | What it is, where to store it, concurrency, running several applications or versions |
| [Self-contained messages](https://github.com/rdragon/bon/blob/main/docs/self-contained-messages.md) | Working without a layout file: when to use it, and how such messages are read |
| [Evolving your types](https://github.com/rdragon/bon/blob/main/docs/evolving-types.md) | Which changes are safe, conversion rules |
| [Comparison with MessagePack](https://github.com/rdragon/bon/blob/main/docs/comparison.md) | When to choose Bon and when MessagePack for C#: speed, size, changing types, missing features |
| [Troubleshooting](https://github.com/rdragon/bon/blob/main/docs/troubleshooting.md) | Compiler errors, exceptions, inspecting messages |
| [The BON format](https://github.com/rdragon/bon/blob/main/docs/format.md) | The byte-level specification |
| [How serialization works](https://github.com/rdragon/bon/blob/main/docs/serialization-internals.md) | Internals for contributors: generated and runtime writers |
| [How deserialization works](https://github.com/rdragon/bon/blob/main/docs/deserialization-internals.md) | Internals for contributors: how deserializers are created and cached |
| [How schemas and layouts are loaded](https://github.com/rdragon/bon/blob/main/docs/schema-loading-internals.md) | Internals for contributors: what happens when a serializer is created, temporary layout IDs, structures |

## Limitations

- **Messages do not stand on their own.** You need the layout file to read your own types, unless you accept larger messages, see above.
- **No custom serialization.** The only way to control serialization is with attributes. You cannot add support for types that you do not own, except enums, and there is no hook into the process.
- **The serializer context only searches its own project for `[BonObject]` types**, and adds the types that those refer to, also from other projects. For a type in another project that none of them refers to, add `[BonIncludeType(typeof(X))]` to the context.
- **Generic types** are supported, but only closed types that occur in a non-generic `[BonObject]` type or in a `[BonIncludeType]` attribute on the context. If a serializable type has a member `Node<int>`, then `Node<int>` can be serialized, but `Node<long>` cannot without `[BonIncludeType(typeof(Node<long>))]`.
- **Not human readable.** `BonSerializer.Describe` shows the contents of a message as text, but without the names of your types and members.
- **C# only.** There is no other implementation of BON, so all applications that exchange messages must use this library.
- **Target framework.** The packages target .NET 11. The source generator emits C# 12 code.
- **No NativeAOT.** Bon uses reflection and creates generic methods at run time, so it does not work in an application that is published with NativeAOT.

## Security

Only deserialize trusted data. Bon is not designed to handle hostile input.

Bon does protect against the simplest attacks: a few bytes cannot claim a huge collection or string and make Bon allocate gigabytes (unless you deserialize from a stream that cannot seek), and deeply nested data gives an exception instead of a stack overflow. If you cannot avoid messages from an untrusted source, read [Untrusted messages](https://github.com/rdragon/bon/blob/main/docs/troubleshooting.md#untrusted-messages) for what you have to do yourself.

## License

[ISC](https://github.com/rdragon/bon/blob/main/LICENSE)
