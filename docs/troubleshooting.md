# Troubleshooting

- [Compiler errors](#compiler-errors)
- [Exceptions at run time](#exceptions-at-run-time)
- [Untrusted messages](#untrusted-messages)
- [Inspecting messages](#inspecting-messages)

## Compiler errors

The source generator reports problems with your types as compiler errors with an ID of the form `BONnnnn`.

| ID | Message (abbreviated) | Fix |
| --- | --- | --- |
| BON1124 | Type should be public or internal. | Make the type `public` or `internal`. Nested private types and types with the `file` modifier are not supported. |
| BON1761 | Type must have a `BonObjectAttribute`. | A type that you use as a member type, or in `[BonDerivedType]`, needs `[BonObject]`. Types that Bon does not support at all, such as `SortedSet<T>` or `Uri`, end up here as well. |
| BON2085 | The `BonMember` attribute cannot be used on static members. | Remove `[BonMember]`, or make the member an instance member. This also applies to `const` fields. |
| BON2677 | The class does not have an accessible empty constructor nor a constructor with the correct parameter names and types. | Add a parameterless constructor, or a constructor with one parameter per serialized member (same name, same type). See [Creating instances](defining-types.md#creating-instances-setters-and-constructors). |
| BON3183 | Multiple IDs for type `X` of interface `Y` found. | List an implementation once in the `[BonDerivedType]` attributes. |
| BON3348 | The `BonMember` attribute can only be used on public or internal members. | Make the member public or internal. If it is declared in another project, make it public or use `[InternalsVisibleTo]`. |
| BON3974 | The type must be a non-abstract class or struct implementing `X`. | Fix the type in the `[BonDerivedType]` attribute. For a [generic interface](defining-types.md#generic-types), the type must be assignable to every closed form that is used, such as `X<int>`. |
| BON4052 | The `BonDerivedType` attribute can only be used on interfaces and abstract classes. | Make the class abstract, or remove the attribute. |
| BON4471 | Member cannot be serialized because it is hidden. | A member hides a serialized member of a base class. Rename one of them, or give the new member the same ID to replace the inherited one. |
| BON5347 | A member ID cannot be negative or `int.MaxValue`. | Use IDs from 0 up to, but not including, `int.MaxValue`. |
| BON5713 | Member does not have an accessible getter. | Add a public or internal `get` accessor. If the member is declared in another project, make the getter public or use `[InternalsVisibleTo]`. |
| BON6172 | Member does not have an accessible setter. | Add a public or internal `set` or `init` accessor, or add a constructor that takes all serialized members. A field can only be `readonly` if there is such a constructor. |
| BON6358 | The generic type leads to too many types. | A class such as `Node<T>` has a member of type `Node<T[]>`, directly or via other types, which leads to an infinite number of types. Change the type of the member. A chain of more than 200 generic types that refer to each other is also rejected, even if it ends. Make the chain shorter, for example by using fewer generic types. |
| BON6697 | Cannot use reserved ID. | The ID is listed in `[BonReservedMembers]`. Choose another ID. |
| BON6948 | Multiple members with ID `n` found. | Give every member of the type a unique ID. |
| BON7305 | The type in the `BonIncludeType` attribute must have type arguments. | Use a closed type, such as `typeof(Node<int>)` instead of `typeof(Node<>)`. |
| BON7436 | The class cannot be nested in another type or have type parameters. | Move the class marked with `[BonSerializerContext]` out of the other type, or remove its type parameters. |
| BON8275 | `BonDerivedType` attribute with a negative ID. | Use IDs of 0 or more. |
| BON8468 | Cannot handle type. | The type is of a kind that Bon cannot handle. Use a supported type for the member. |
| BON8791 | The `required` keyword is not allowed on an ignored member. | Add `[BonMember]` or remove `required`. For a member of a base class you can also mark the constructor with `[SetsRequiredMembers]`. |
| BON8876 | The interface or abstract class must have at least one `BonDerivedType` attribute. | Add `[BonDerivedType(id, typeof(Implementation))]`. |
| BON8958 | Multiple members with ID `n` for interface `X` found. | Give every `[BonDerivedType]` on the type a unique ID. |
| BON9622 | The class must be a partial class. | Add `partial` to the class marked with `[BonSerializerContext]`. |
| BON9778 | A member cannot have both a `BonMember` and a `BonIgnore` attribute. | Remove one. |
| BON9999 | An unexpected exception in the generator, with its stack trace. | This is a bug in Bon. |

### The generated code does not compile

- Make sure there is only one context class per project, and that it has a unique name in that project.
- If you reference Bon as a project and not as a package, the generator has to be referenced as an analyzer:

  ```xml
  <ProjectReference Include="..\Bon.SourceGeneration\Bon.SourceGeneration.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  ```
- If the IDE shows stale generated code, let the compiler write the generated code to disk. Build with `dotnet build --no-incremental -p:EmitCompilerGeneratedFiles=true`, or set the property in the project file:

  ```xml
  <PropertyGroup>
    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  </PropertyGroup>
  ```

  The files are written to the `generated` directory in the intermediate output directory, for example `obj/Debug/net11.0/generated`.

## Exceptions at run time

| Exception | Message | Cause |
| --- | --- | --- |
| `InvalidOperationException` | No schema for type `X` found. Perhaps this type is missing a `[BonObject]` attribute, or a `[BonIncludeType]` attribute on the serializer context? | You serialized or deserialized a type that Bon does not know. It lacks `[BonObject]`, it is in another project and no type of the context's project refers to it, it is `object`, it is a collection type that is not [supported](defining-types.md#supported-types), such as `SortedSet<T>`, or it is a generic type that does not occur in a `[BonObject]` type in a closed form. For a type in another project or a generic type, add [`[BonIncludeType(typeof(X))]`](defining-types.md#including-other-types-bonincludetype) to the context. |
| `InvalidOperationException` | Cannot serialize `X` as `Y` because this type has not been registered via the `[BonDerivedType]` attribute. | Add `[BonDerivedType(id, typeof(X))]` to `Y`. This is also needed if a base class of `X` is already listed. |
| `InvalidOperationException` | Cannot serialize `X` as `Y` because the members of the derived class would be lost. | The value is an instance of a class that derives from the declared, non-abstract class `Y`. Use an [interface or abstract class](defining-types.md#interfaces-and-abstract-classes-bonderivedtype) that lists both classes instead of `Y`. |
| `InvalidOperationException` | The source generator did not find the class `X`. | The class passed to `CreateAsync` or `Create` does not have `[BonSerializerContext]`, or the generator did not run. |
| `InvalidOperationException` | Cannot serialize `X` because the source generator has no access to the member `Y` of `Z`, which has a `[BonMember]` attribute. | While creating the serializer, Bon found a serialized member in another project that the generated code [cannot access](defining-types.md#members-without-access). Make the member public, or make it internal and use `[InternalsVisibleTo]`. |
| `LayoutNotFoundException`, which is a `DeserializationFailedException` | No layout with ID `n` found. | The message was written with a layout that this serializer does not know. Call `await serializer.LoadLatestLayoutsAsync()`, and check that you use the right [layout file](layout-file.md). A serializer [without a layout file](self-contained-messages.md) can only read messages that contain the layouts. |
| `InvalidOperationException` | This layout file is read only. | A [`FileSystemLayoutFile`](layout-file.md#filesystemlayoutfile) with `readOnly: true` was asked to add layouts. The file does not contain all the types in your context. |
| `InvalidOperationException` | The layout file has decreased in size. | The [layout file](layout-file.md) was replaced by a smaller one. Restore the latest version. |
| `InvalidOperationException` | Dictionary was modified. / Set was modified. | The collection changed while it was being serialized, for example because of another thread. |
| `IOException` | Failed to save the new layouts to the storage. | Three attempts to append to the layout file lost the race against other writers. Retry. |
| `DeserializationFailedException` | n bytes were not read. | The `byte[]` or `ReadOnlyMemory<byte>` contains more than one message, or trailing data. If the message is only a part of an array, pass only that part: `bytes.AsMemory(start, length)`. If it contains several messages after each other and you do not know where each one ends, create one `var stream = new MemoryStream(bytes)` and call `Deserialize` on it until `stream.Position == stream.Length`. After an exception the position can be anywhere, also at the end. So if you want to try a message again, for example after `LoadLatestLayoutsAsync`, save the position before each call and restore it first. If the messages are small, `new MemoryStream(bytes, 0, bytes.Length, writable: false, publiclyVisible: true)` is faster, because Bon can then access the array. |
| `DeserializationFailedException` | Unknown schema type n. | The data is not a BON message, or it is corrupt. |
| `DeserializationFailedException` | Unexpected layout ID n, expected m. | The layout file is corrupt. |
| `DeserializationFailedException` | Unknown layout ID n. | The layout file or a [self-contained message](self-contained-messages.md) is corrupt: it refers to a layout that it does not contain. |
| `DeserializationFailedException` | Layout ID out of range. / Member ID out of range. / Member count out of range. | The message or the layout file is corrupt. |
| `DeserializationFailedException` | Layout n has no members. / The members of layout n are not in ascending order. / The members of a union must be records. / Layout n starts a chain of more than 10 records that each only contain the next one. | A [self-contained message](self-contained-messages.md) is corrupt or malicious. |
| `DeserializationFailedException` | Unknown union ID n. | The data is corrupt: the layout of the interface or abstract class does not contain this ID. |
| `DeserializationFailedException` | Invalid element count. / Invalid string length. / Invalid decimal. | The data is corrupt. |
| `DeserializationFailedException` | A dictionary key is null. | The key type of the dictionary was changed into an [incompatible type](evolving-types.md), a `(K, V)?[]` that contains `null` is read as a dictionary, or the data is corrupt. |
| `DeserializationFailedException` | More than n elements of a set or keys of a dictionary have colliding hash codes. | The message exceeds the limit that you set with [`MaxCollisions`](#limiting-collisions). The data is malicious, or the type of the elements or keys has poor hash codes. |
| `DeserializationFailedException` | The header is too long. | The layouts in a [self-contained message](self-contained-messages.md) take up more than 1 MB. The data is corrupt or malicious. |
| `InvalidOperationException` | The layouts are too long to include in the message. | The types that the message can contain have so many members that their layouts take up more than 1 MB. Use a [layout file](layout-file.md). |
| `InvalidOperationException` | The message can contain a chain of more than 10 structs that each only contain the next one. A class that is written as an interface or abstract class counts too. | A [self-contained message](self-contained-messages.md) cannot contain such a chain. Remove some of the structs, or use a [layout file](layout-file.md). |
| `DeserializationFailedException` | The schema is nested too deeply. | The header contains more than 100 arrays or tuples inside each other. The data is corrupt or malicious. |
| `DeserializationFailedException` | The data is nested too deeply. | A value of a recursive type, such as a linked list, is nested so deeply that reading it would overflow the stack. |
| `InvalidOperationException` | The value is nested too deeply. Perhaps it refers to itself? | You serialized an object that contains itself (directly or via other objects), or a very deep structure. Bon does not support references, so store for example an ID instead. |
| `EndOfStreamException` | | The message is truncated, or the data is corrupt: the collections in the message together claim more elements than there are bytes. |

When data cannot be converted to the type you asked for (see [Evolving your types](evolving-types.md#changing-the-type-of-a-member)), you do not get an exception. You get `default`, which is `null` or `0`. A member with an incompatible type keeps the default that you declared. If `Deserialize<T>` returns something unexpected, look at the message with [`Describe`](#describe).

## Untrusted messages

Messages that come from an untrusted source, such as a public endpoint, can be corrupt on purpose. Bon protects the process against the following:

- **Large element counts.** The collections in a message together cannot have more elements than there are bytes, and a string cannot claim more bytes than there are left. This check needs a stream that supports seeking, so prefer a `byte[]`, a `ReadOnlyMemory<byte>` or a `MemoryStream`.
- **Deep nesting.** Arrays and tuples in the header can be nested at most 100 levels deep. Values of recursive types can be nested as deep as the stack allows, usually thousands of levels. Beyond that you get an exception instead of a stack overflow, which would terminate the process. Rejecting such a message takes about 3 milliseconds, also if the message is only 10 bytes long.

You still have to do the following yourself:

- **Limit the size of a message** before you pass it to Bon. The result can take up much more memory than the message, because a single byte in the message can become an object. In a [self-contained message](self-contained-messages.md) it can even become 10 objects inside each other, if your type can contain itself. So 1 MB can become 10 million objects, which is 1 GB if each of them takes up 100 bytes. Collections that your own constructors and initializers create come on top of that. For 1 MB of messages, `Describe` needs up to about 5 GB. It throws an `OutOfMemoryException` if the text would be longer than about 1 billion characters, which is the maximum length of a string in .NET.
- **Be careful with your own recursive code.** Bon stops before the stack is full, but the result can still be thousands of levels deep if a type can contain itself. A method of your own that follows these levels, such as an `Equals`, `GetHashCode` or `ToString`, can then cause a stack overflow, which terminates the process. The methods that C# generates for a `record` are recursive as well. Bon itself calls `GetHashCode` and `Equals` for the elements of a set and the keys of a dictionary. Check the depth with a loop first, or do not use recursive types in these messages.
- **Limit collisions in sets and dictionaries.** A sender can choose elements or keys that all end up in the same bucket of the hash table, for example numbers, `Guid`s or structs that contain them. Reading them then takes time that grows with the square of their number: 100,000 `long`s (800 KB) can take 10 seconds. To prevent this, set the option [`MaxCollisions`](#limiting-collisions).
- **Catch all exceptions**, not only `DeserializationFailedException`. Invalid data can also result in an `EndOfStreamException`, or in an exception from your own code, such as constructors and setters.
- **Be careful with messages that have many different headers.** For every new combination of header and target type Bon creates a deserializer and keeps it in memory for as long as the serializer lives. A sender that keeps inventing headers makes the memory usage grow, by around 3 kB for a header of 35 bytes. The layouts in a [self-contained message](self-contained-messages.md) are part of the header. If anyone can send you messages, limit the number of messages per sender or recreate the serializer periodically.
- **Protect the layout file.** Bon trusts its contents, so only your own applications should be able to change it. Whoever can change it can make messages unreadable or let them be read with wrong values.
- **Limit how often you load the layouts again** if you do that after a `LayoutNotFoundException`. A sender can put any ID in a message, and `LoadLatestLayoutsAsync` contacts the storage every time.
- **Validate the result.** The compiler and your constructors do not protect you here:
  - Data that does not fit your type becomes `default` without an exception, see [Evolving your types](evolving-types.md#changing-the-type-of-a-member).
  - A member that cannot be `null` according to its type, such as a `string`, can still be `null`. A `required` member can be missing.
  - An enum can have a number that does not belong to any of its names, and a `float` or `double` can be `NaN` or infinite.
  - The setters and constructors of your types are called with these values.

### Limiting collisions

```cs
BonSerializer serializer = BonSerializer.Create(new BonSerializerContext(), new() { MaxCollisions = 100 });
```

`CreateAsync` has the same option. If more than this number of different elements or keys end up in the same bucket of a set or dictionary, `Deserialize` throws a `DeserializationFailedException`. This works for all types, also your own.

- By default there is no limit, because valid data can also exceed it if the type has poor hash codes. For example, a struct without its own `GetHashCode` can have the same hash code for many values, and so can a `KeyValuePair<TKey,TValue>` with a `string` or another reference type in it (a tuple does not have this problem). A `long` that contains two small numbers (`x << 32 | y`) has the hash code `x ^ y`. `Serialize` does not check the limit, so you could write a collection that you cannot read.
- 100 is a good start. Values with normal hash codes rarely have more than 10 in one bucket. Use a higher number if valid data is rejected, or a lower number for more protection.
- A sender can still make reading slower, up to the limit. Equal elements do not count, but each of them is compared with all elements in its bucket, and can take up only one byte. So with 100, reading a message of 1 MB can take about 0.3 seconds, and with 1000 ten times as long. A struct without its own `Equals` can take about five times longer than that, because .NET then compares it with reflection. A `record struct` does not have this problem. The time grows with the size of the message, not with its square.
- Collections with no more elements than the limit are read just as fast as without it. Larger ones of numbers take up to about 20% longer.
- The limit only applies while Bon reads the message. If your own code copies the elements to another set or dictionary, they can collide there.

## Inspecting messages

All of these methods are on `BonSerializer`.

### `Describe`

Shows the contents of a message as text, without needing the type:

```cs
Console.WriteLine(serializer.Describe(bytes));
// Header  2 bytes  02 03
// Body    31 bytes
// Type    Record_3?
//
// Record_3 {
//     Member_1 = "Rex",
//     Member_2 = 5: Record_1 { Member_1 = 42 },
//     Member_4 = [1.5, NaN, null]
// }
//
// class Record_3(
//     string? Member_1,
//     Union_2? Member_2,
//     FractionalNumber?[]? Member_4
// );
//
// class Union_2(
//     Record_1 Member_5
// );
//
// class Record_1(
//     int Member_1
// );
```

- **Names.** The real names are not stored in a message. `Record_3` is a class or struct with layout 3, and `Union_2` an interface or abstract class with layout 2. `Member_4` is the member with ID 4. A class or struct without members is shown with the member `Member_2147483647 = null`, which Bon adds itself.
- **Types.** The message does not contain the exact type of every member. `FractionalNumber?` is a `float?` or `double?`, `WholeNumber?` is a nullable unsigned integer or `bool?`, and `SignedWholeNumber?` is a nullable signed integer, `DateTime?`, `DateTimeOffset?`, `TimeSpan?` or `TimeOnly?`. See [all types](format.md#schema-types).
- **Interfaces and abstract classes.** The value starts with the ID of the implementation, which is `5` here.
- **Types that are stored as a number.** A `bool`, an enum, a `DateTime`, a `TimeSpan` and similar types are shown as a number, because the message does not tell them apart from numbers. For a date with a time or a `TimeSpan` this is the number of ticks.
- **Several messages.** If the array contains more messages after each other, then all of them are described. A class that was already shown for an earlier message is not shown again. In a [self-contained message](self-contained-messages.md) the names only have a meaning together with the header, so look for its classes at the first message with the same header. Bytes that do not belong to a message are also read as a message, so they give an extra message or an error.
- **Errors.** If a message cannot be read, `Describe` does not throw an exception. The text then ends with the part of the message that could be read, followed by a line such as `Error   Unknown union ID 7.` The length of the body is then the number of bytes that were read. If the header cannot be read, for example because of an unknown layout, only the error is shown for that message. The messages after it are not shown, because it is not known where they start.

If the error is that a layout is not found, call `LoadLatestLayoutsAsync` and try again. The message probably comes from another application.

### `DescribeSchema`

Shows how the serializer writes a type. The first line is the type, followed by the classes that it refers to:

```cs
Console.WriteLine(serializer.DescribeSchema<List<Dog>>());
// Record_1?[]?
//
// class Record_1(
//     string? Member_1,
//     int Member_2
// );
```

The numbers in the names are those of the layout file. A [self-contained message](self-contained-messages.md) has its own numbers, so there the same class can have another name. If the serializer does not use a layout file, the numbers only have a meaning inside this text.

### `DescribeKnownLayouts`

Shows all layouts that the serializer has loaded, with the names of your types. Use it to find out which type the `Record_1` in the output of `Describe` is:

```cs
Console.WriteLine(serializer.DescribeKnownLayouts());
// // MyApp.Cat, MyApp.Dog
// class Layout_1(
//     string? Member_1,
//     int Member_2
// );
//
// class Layout_2(
//     Record_1?[]? Member_1
// );
```

- **Several names.** Types with the same member IDs and member types share a layout, so the message does not tell which of them was written.
- **No names.** None of your current types are written with this layout. It belongs for example to an older version of a type, or to another application.
- **`Layout_1`, `Record_1` and `Union_1`** are the same layout. A layout does not contain whether it belongs to a class or to an interface, but the members that refer to it do.
- **Self-contained messages.** Do not look up the names from a [self-contained message](self-contained-messages.md) here. It has its own numbers, so its `Record_1` can be another type than `Layout_1`.
- The text is empty if the serializer does not use a layout file.

### `DescribeLayouts`

`BonSerializer.DescribeLayouts(byte[] layoutFile)` shows the contents of a layout file in the same way, but without needing a serializer and without the names of your types. See [Looking inside the file](layout-file.md#looking-inside-the-file).

See [the BON format](format.md) if you want to decode the bytes of a message by hand.
