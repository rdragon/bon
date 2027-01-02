# How serialization works

This page describes the internals of the serializer, for people who work on Bon itself. You do not need it to use Bon. The runtime code is in [`Bon.Serializer/Serialization`](../Bon.Serializer/Serialization) and the code that is generated at compile time comes from [`WriterGenerator`](../Bon.SourceGeneration/CodeGenerators/WriterGenerator.cs). The bytes that end up in the message are described in [the BON format](format.md). See [how deserialization works](deserialization-internals.md) for the other direction.

Serialization is a lot simpler than deserialization. There is only one schema involved (the one of the type you serialize), so there are no conversions and no skipping. The type you pass in decides everything.

## What `Serialize<T>` does

`BonSerializer.Serialize<T>` uses a `BonWriter`, which collects the bytes in a buffer. It does three things:

1. It gets the `MessageFormat<T>` from the `MessageFormatStore`. This contains the bytes of the header, and the writer of `T`: a delegate of type `Action<BonWriter, T>`. The first time that a `T` is serialized or deserialized, the header is created from the schema of `T`, which comes from the `SchemaStore`. A serializer [without a layout file](self-contained-messages.md) includes the layouts in the header. The writer comes from the `WriterStore`.
2. It writes the **header**.
3. It calls the writer, which writes the **body**.

Some details:

- The writer is chosen by the static type `T`, never by `value.GetType()`. Only the writer of a [union](#unions) looks at the actual type to choose the implementation. The writer of a class throws if the actual type is a derived class, because the members of the derived class would be lost.
- Nothing is inspected before writing. The value is walked once.
- `BonWriter` is faster than `BinaryWriter` because it does not call the stream for every value. It writes its buffer (4096 bytes, or more if an earlier message needed more) to the stream when the buffer is full and at the end of the message, so a large message does not have to fit in memory. The buffer is borrowed from the `ArrayPool`.
- Every thread keeps one `BonWriter` with its buffer for the next message (`BonWriter.Rent` and `Return`), because creating them takes about as long as writing a small object. A buffer of more than 64 KB is not kept.
- If serializing the value fails, a part of the message can already have been written to the stream. The other overloads do not have this problem, because they return or copy the message at the end. If an `IBufferWriter<byte>` itself throws during that copy, a part of the message can be left in it.
- The `byte[]` overload of `Serialize` uses a `BonWriter` without a stream. Its buffer grows until it contains the complete message. The `IBufferWriter<byte>` overload does the same, and then copies the message to the buffer writer.
- The schema of `T` is found in `SchemaStore.GetOrAddSchema`. The schemas of `[BonObject]` types (and their layout IDs) are registered when the serializer is created, from the generated `LoadSchemas` method. Schemas of arrays, dictionaries and tuples are built from the schemas of their elements the first time they are needed. A dictionary gets the schema of an array of two-element tuples, which is how it is written. If no schema can be found, an `InvalidOperationException` suggests a missing `[BonObject]`. See [the layout file](layout-file.md) for how layout IDs come to exist.

### Top-level numbers

If `T` is one of the eight integer types (`byte` up to `ulong`), `Serialize<T>` does not use the writer from the store. It uses `TopLevelNumberWriter` instead, which picks the smallest schema type that the value fits in and writes the schema type byte followed by the value. That is how `Serialize(42)` becomes `06 2A`, see [the format](format.md#top-level-numbers-are-shrunk). Nullable numbers are not shrunk.

The internal method `SerializeWithoutShrinking` skips this step. The unit tests use it to get a message with the schema type of `T`.

## Where writers come from

`WriterStore` keeps a `ConcurrentDictionary<Type, Delegate>` with one writer per type. It is filled in three ways, in this order:

1. **Native writers**, by `AddNativeWriters`, when the serializer is created.
2. **Generated writers**, registered by the generated `Run` method through `BonFacade.AddWriter`, right after that. If a type is registered twice, the last one wins.
3. **Runtime writers**, created by `CreateWriter` the first time a type is requested that is not in the dictionary yet.

Whatever the source, a writer for a given type must produce exactly the same bytes. The comments in the code refer to *bookmarks* (a number in a comment) to mark every place where the same piece of format is implemented. Search for the number when you change one of them. For example `791351735` is arrays, `662741575` dictionaries, `747115664` tuples, `831853187` records, `628227999` unions and `659516266` the native types.

### Native writers

The **native types** are all [supported types](defining-types.md#supported-types) that are not generic, not a collection and not your own: numbers, `string`, `bool`, `char`, `Guid` and the date and time types. The schema of a native type is a native schema.

`NativeSerializer` has a `Write...` method for every native type, and for its nullable form: `WriteInt` and `WriteNullableInt`, `WriteString`, `WriteGuid`, `WriteDateTime`, and so on. They are registered in `AddNativeWriters`, and the generated code calls them directly. The generator builds the method name from the type name (`"NativeSerializer.Write" + type`), so the names are not free to choose.

There are two methods for each type, because a nullable value type is a different type than its non-nullable form, with a different format (see [numbers](format.md#numbers)), and because you cannot cast an `Action<BonWriter, int?>` to an `Action<BonWriter, int>`. Reference types such as `string` only need one.

A non-nullable type that always takes up the same number of bytes, such as `int`, also has a method that writes to a `Span<byte>` instead of a `BonWriter`: `WriteInt(Span<byte>, int)`. Only the generated code uses it, to write [multiple members at once](#generated-writers).

### Generated writers

The source generator writes a static method per type, in the generated context class. This is why serializing your own types is fast: no reflection and no lookups. A `Person` with an `int`, a `string`, a `List<int>` and an `Address` produces this (trimmed, the real names are numbers):

```cs
public static void Write1(BonWriter writer, Person value)
{
    NativeSerializer.WriteInt(writer, value.Age);
    NativeSerializer.WriteString(writer, value.Name);
    WriteNullable2(writer, value.Scores);
    WriteNullable3(writer, value.Home);
}

public static void WriteNullable1(BonWriter writer, Person maybeValue)
{
    if (maybeValue is not { } value)
    {
        NativeSerializer.WriteByte(writer, NULL);
        return;
    }
    if (value.GetType() != typeof(Person))
    {
        NativeSerializer.ThrowDerivedType(value, typeof(Person));
    }
    NativeSerializer.WriteByte(writer, NOT_NULL);

    Write1(writer, value);
}

public static void WriteNullable2(BonWriter writer, List<int> values)
{
    NativeSerializer.WriteNumbers<int>(writer, values);
}

// ...and Write3 and WriteNullable3 for Address.
```

And in `Run`: `bonFacade.AddWriter(typeof(Person), new Action<BonWriter, Person>(WriteNullable1));` The method of a struct is wrapped in a lambda, because the JIT compiler can inline a lambda and then the struct does not have to be copied.

How it fits together:

- **Names.** `Write` or `WriteNullable`, followed by a number. The number is an ID that the generator hands out per type. The reader generator uses the same IDs, so `Write1` and `Read1` belong together.
- **Members are written in order of ascending ID.** Each member is written by the native method for its type, or by a call to the generated method of its type. The format has no separators, so this is all there is to a record.
- **Fixed widths.** If a type or tuple has multiple members in a row that always take up the same number of bytes (such as `int`, `bool`, `double` and `DateTime`, but not `string` or `int?`), then `BonWriter.Take` returns the room for the bytes of all of them at once. Each member is then written by the `Span<byte>` method for its type. An enum is written by the method for its underlying type, not by its own generated method.
- **Recursion.** The generated methods call each other directly by name, so a type that contains itself just works. The deserializer needs factories for this, the serializer does not. The `Write` method of a class or struct that can contain itself, directly or via other types, starts with a call to `BonWriter.EnsureSufficientStack()`. It throws an exception if a value is nested so deeply that writing it would overflow the stack.
- **What gets a method.** Every class, struct, interface and enum with `[BonObject]`, plus enums that are used as a member type. A generic `[BonObject]` type gets a method for every combination of type arguments that occurs, such as `Box<int>` and `Box<string>`. Arrays, dictionaries, tuples and `KeyValuePair<,>` get a method when they are the type of a member (or of an element of one). A `List<int>` that does not occur in any `[BonObject]` type has no generated writer and falls back to a [runtime writer](#runtime-writers).
- **What is registered in the store.** Everything, except for the non-nullable version of a reference type. A class is registered as its nullable writer (`typeof(Person)` is the same type as `Person?` at runtime), and `Write1` is only called by `WriteNullable1` and by other generated code. A struct is registered twice, for `Point` and for `Point?`, because these are different types.

What each kind of type generates:

| Type | Methods | What is written |
| --- | --- | --- |
| Class, struct | `Write` and `WriteNullable` | `Write` writes the members. `WriteNullable` writes `FF` for `null`, or `FE` and then calls `Write`. |
| Interface, abstract class | one | `FF` for `null`, otherwise the ID from `[BonDerivedType]` followed by the members of the implementation, see [unions](#unions). |
| Enum | `Write` and `WriteNullable` | The underlying value, using the writer of the underlying type. |
| Array, `List<T>`, other collections | one | `FF` for `null`, otherwise the count and the elements. |
| Dictionary | one | `FF` for `null`, otherwise the count and for every entry the key and the value. |
| Tuple, `KeyValuePair<,>` | one per form (`(T1, T2)` and `(T1, T2)?`) | The items. The nullable form starts with `FE`, or is `FF`. |

Some less obvious points:

- Arrays, `List<T>`, `IList<T>` and `IReadOnlyList<T>` are written with a `for` loop. `ICollection<T>`, `IReadOnlyCollection<T>` and `IEnumerable<T>` have no indexer, so they are first copied to an array with `ToArray()`. The count must be written before the elements.
- Collections of non-nullable numbers (`byte` up to `ulong`, `float` and `double`) and enums, except for sets, are written all at once by `NativeSerializer.WriteNumbers`, because these values have the same bytes in the message as in memory. Something else than an array or `List<T>` is first copied to an array.
- Collections of nullable numbers (`byte?` up to `ulong?`, `float?` and `double?`), except for sets, are written by `NativeSerializer.WriteNullableNumbers`. It writes the same bytes as writing the numbers one by one, but without branches that depend on whether a number is null or on its size (except for integers that take 9 bytes), because the processor often cannot predict these. It is usually slower for collections with only one or two elements, if almost all numbers are `null`, if almost all integers take up one byte and almost none are `null`, and if almost all `float?` or `double?` values are zero.
- A dictionary or set is written with `foreach`. The count is written first, and if the number of entries that were actually written differs from the count (for example because another thread changed the collection), an `InvalidOperationException` ("Dictionary was modified." or "Set was modified.") is thrown.
- A record without members gets a *virtual member* `_` of type `string` that is always written as `null`. Its ID is `int.MaxValue`, which members of your own cannot have, so its data is never read into one of them. That way every record takes up at least one byte, which stops a small message from being turned into a huge object by the deserializer.

#### Unions

A union is an interface or abstract class. Its generated writer is a `switch` over the runtime type (trimmed):

```cs
switch (value)
{
    case Cat obj when obj.GetType() == typeof(Cat):
        IntSerializer.Write(writer, 1);   // the ID from [BonDerivedType]
        Write4(writer, obj);              // the non-nullable writer: no FE marker
        break;

    default:
        throw new InvalidOperationException("Cannot serialize '...' as '...' because this type has not been registered via the [BonDerivedType] attribute.");
}
```

The type has to match exactly. Otherwise a class that derives from `Cat` but that has no `[BonDerivedType]` attribute would be written as a `Cat`, and its own members would be lost. Structs have no such check. The members are written by the non-nullable writer of the implementation, because the ID already serves as the null/not-null marker.

### Runtime writers

`WriterStore.CreateWriter` creates a writer for a type that no one registered. It only knows the built-in generic shapes. It tries them in this order:

1. **`KeyValuePairHelper`**: `KeyValuePair<TKey, TValue>` (and its nullable form) is converted to a tuple `(TKey, TValue)`, and the writer of that tuple is used.
2. **Collection types**: arrays, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>`, `IReadOnlySet<T>`, written as an array. The set types have their own writer, which does not copy the set.
3. **Dictionary types**: `Dictionary<,>`, `IDictionary<,>` and `IReadOnlyDictionary<,>`, written as an array of key/value tuples.
4. **Tuples** with two or three items, nullable or not.
5. Otherwise an `InvalidOperationException` is thrown ("No writer for ... could be constructed. Perhaps this type is missing a [BonObject] attribute, or a [BonIncludeType] attribute on the serializer context?"). `Serialize` does not get this far for such a type, because it first needs the schema of the type, and creating that schema fails with a similar message.

The writers are created by a generic method that is called through reflection (`MakeGenericMethod`), once per type. The delegate it returns does not use reflection. An element, key, value or tuple item gets its writer from `GetWriter<T>`, so a `Person[]` uses the generated writer of `Person` for its elements. Because of this, the runtime writers never have to deal with recursion: only collections and tuples are created here, and a type cannot contain itself through those alone.

If two threads request the same writer at the same time, `GetOrAdd` can create it twice, and one is thrown away. This is harmless.

The runtime array writer writes numbers and enums all at once, like the generated writers. For other elements it uses the collection as it is if it is an array or `List<T>`, and copies it with `ToArray()` otherwise.
