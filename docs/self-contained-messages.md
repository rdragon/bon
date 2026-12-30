# Self-contained messages

A normal message refers to layouts by number, and you need the [layout file](layout-file.md) to read it. A **self-contained** message starts with the layouts that are needed to read it. No layout file is involved.

The first part of this page is about using them. The rest, from [What is in the message](#what-is-in-the-message), describes the internals, for people who work on Bon itself.

## Using them

```cs
BonSerializer serializer = BonSerializer.Create(new BonSerializerContext());
```

This creates a serializer without a layout file. All its messages are self-contained. Nothing is loaded or saved, so `Create` is not asynchronous.

- **Every serializer can read self-contained messages**, also one with a layout file. [Evolving your types](evolving-types.md) works in the same way.
- **A serializer without a layout file only reads messages that do not need one.** Any other message gives an `InvalidOperationException` ("No layout with ID n found.").
- **The messages are larger.** The layouts take up 2 bytes or more for each member of each type that the message can contain, also if a value does not occur in the message. All implementations of an interface are included. A `Person` with one `int` takes 12 bytes instead of 7. The layouts are written once per message, so they hardly matter for a message with a large collection.
- **Some unusual types are not supported.** The layouts can take up at most 1 MB, and a chain of structs that each only contain the next one can have at most 10 structs. A class around such a chain counts too if it is written as an interface or abstract class. For types that exceed these limits `Serialize` and `Deserialize` throw an `InvalidOperationException`.

This is a good choice for files, exports, caches, and messages for others who do not have your layout file. For many small messages a layout file is better.

If an application needs both kinds of messages, create two serializers. If the messages come from an untrusted source, read [Untrusted messages](troubleshooting.md#untrusted-messages).

## What is in the message

With `Person` a class that has one `int` member with ID 1, `new Person { Age = 42 }` is written as:

```
00 05                 self-contained, 5 bytes follow
02 01                 the schema of the value: NullableRecord, layout 1
01                    layout 1 has 1 member
01 09                 member ID 1, schema Int
FE 2A 00 00 00        body
```

The body is the same as in any other message. Only the header differs. See [the BON format](format.md#self-contained-messages) for the exact rules.

The layouts have the IDs 1, 2, 3, ... in the order in which they are first referred to. These IDs only have a meaning **inside the message**: layout 1 of another message can be something else.

A schema that does not refer to any layout, such as that of an `int[]`, gives the same message as a serializer with a layout file would write.

## Creating the serializer

`BonSerializer.Create` runs the same [steps](schema-loading-internals.md) as `CreateAsync`, with an `InMemoryLayoutFile`, and then clears the `LayoutStore`. The schemas in the `SchemaStore` keep their layout IDs and members, and `LayoutWriter` uses these to write the layouts in the header. The store has to be empty, because the IDs have no meaning outside of the serializer. A message that needs a layout file would otherwise be read with the wrong layouts.

The header is created once per type, the first time that the type is serialized or deserialized. It is kept in `MessageFormat<T>`.

## Reading a message

`Deserialize<T>` tries the following, from fast to slow:

1. **The message starts with the exact header that this serializer writes for `T`.** The header is skipped and the generated reader is used. This does not happen if the header is not in the buffer yet, which is the case for [most streams](deserialization-internals.md#deserializers-and-the-store). It also does not happen in a serializer with a layout file, because that one writes another header.
2. **The header has been read before as `T`.** `MessageFormat<T>.SelfContainedReaders` is a dictionary from the bytes of the header to the deserializer. The header is looked up where it is in the buffer, so nothing is allocated for it and the layouts in it are not read. Only a header that is larger than the buffer of a stream is copied first.
3. **The header is new.** A deserializer is added to that dictionary:
   - If the header is the self-contained header of the current schema of `T`, then it is the generated reader. So a serializer with a layout file also uses the generated reader, and so does a message from a stream.
   - Otherwise `LayoutReader` reads the schema and the layouts, `SelfContainedSchema` [checks them](#checks) and gives the layouts [new IDs](#negative-layout-ids), and `DeserializerStore` creates a deserializer for the resulting schema.

Only the header as a whole is compared. If one type has changed, then the generated readers of the classes and structs that did not change are not used either.

### Which deserializers are created

Bon does not create a deserializer for every layout in the header. It creates one for the schema of the message and the target type `T`. That one asks for the deserializers of its parts, in the same way as for [any other message](deserialization-internals.md#creating-a-deserializer):

- For a class or struct, those of the members are created when the first value of that class or struct is read.
- For an interface or abstract class, those of all implementations are created right away.
- Data that does not exist in the target type gets a skipper, which reads past the bytes.

### What is reused

A deserializer is kept for as long as the serializer lives, and is used for every later message with the same header and the same `T`. Nothing is shared beyond that:

- The same header with another target type is read again, and gets its own deserializers.
- Two different headers do not share the deserializers of their classes, structs and interfaces, also if they contain the same layouts. For example, a `Person` and a `Person[]` with an old layout of `Person` each get their own deserializer for `Person`.

So the memory usage grows with the number of different headers.

## Negative layout IDs

`DeserializerStore` caches deserializers by source schema and target type. It tells the schemas of classes, structs and interfaces apart by schema type and layout ID, and does not look at the members. If the layouts kept the IDs from the message, then two messages with a different layout 1 would share a deserializer, and one of them would be read with the wrong layout.

So `GetSchemaWithUniqueLayoutIds` replaces the IDs by IDs that the serializer has not used before. Every serializer has its own counter for them. If the first header has two layouts, these get the IDs -1 and -2. The layouts of the next header start at -3.

The IDs are negative because the IDs from a layout file are positive, so they are never equal. They only exist in memory and are never written to a message. `BonToJson` and the describe methods do not use deserializers, so they show the IDs from the message.

The source generator also uses negative IDs, as [temporary layout IDs](schema-loading-internals.md#temporary-layout-ids). These are replaced by positive IDs while the serializer is created, so the two never meet.

## Checks

A layout file is written by Bon itself, but a message can come from anywhere. A small message must not be able to take up a lot of memory or time, or cause endless recursion. Therefore:

- The schema and the layouts together can take up at most 1 MB.
- Every layout that is referred to must be in the message.
- A layout must have members, and these must be in ascending order of ID. Without members a value could take up no bytes, and a small message could contain a huge number of values.
- A chain of records that each only contain the next one can have at most 10 records. Such records do not add any bytes to the body, so a single byte could otherwise be read as thousands of nested records. A message with a longer chain is not written either, because it could not be read anymore after one of the types has changed.
- The members of a union must be records. A union inside a union could give endless recursion while its deserializer is created.

A message that does not pass gives a [`DeserializationFailedException`](troubleshooting.md). The checks are done when the layouts are read, so only once per header and target type.
