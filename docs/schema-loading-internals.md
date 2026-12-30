# How schemas and layouts are loaded

This page describes how a serializer gets its schemas and layouts, for people who work on Bon itself. You do not need it to use Bon. The code is in [`Bon.Serializer/Schemas`](../Bon.Serializer/Schemas). For what the layout file is from a user's point of view, see [the layout file](layout-file.md). For the bytes, see [the BON format](format.md#the-layout-file).

Most of what this page describes happens inside `BonSerializer.CreateAsync`, before the first value is serialized. [`SchemaLoader`](../Bon.Serializer/Schemas/SchemaLoader.cs) does that work. Two things happen later: reading the schema in a message header, and [loading new layouts while running](#loading-new-layouts-while-running).

## Schemas, layouts and the stores

- **Records** are classes and structs, and **unions** are interfaces and abstract classes, see [schema types](format.md#schema-types).
- A **`Schema`** says how the bytes of a value are written: a schema type, schema arguments (for arrays and tuples) and, for records and unions, a layout ID and the members. A record or union schema is called a **custom schema**. A **native schema** (`Schema.Int` and so on) consists of only a schema type. Native schemas are shared singletons.
- A **`Layout`** is what is saved in the layout file: an ID and a list of `SchemaMember` (member ID and schema). It has no schema type and no schema arguments. The schema type is already in the message header, and only custom schemas have a layout.
- Arrays and tuples have no layout. There are too many possible combinations, and at the moment the layouts are created we do not know which ones will be used. They are built from the schemas of their elements when they are first needed.
- Schemas that refer to the same layout ID have the same members. Two schemas are equal (see [`SchemaComparer`](../Bon.Serializer/Deserialization/SchemaComparer.cs)) if they have the same schema type and the same layout ID, or, for arrays and tuples, equal schema arguments. Because custom schemas are compared by layout ID, comparing never has to look at members and never has to deal with recursion. The deserializer store uses this comparer to find the deserializer for a schema, see [how deserialization works](deserialization-internals.md#deserializers-and-the-store).

### Examples

Schema arguments are the schemas that a generic schema is built from: one for an array, two or three for a tuple. Native schemas, records and unions have none. These are some types and their schemas (the layout IDs are made up):

| Type | Schema type | Schema arguments | Layout ID |
| --- | --- | --- | --- |
| `int` | `Int` | none | none |
| `List<int>` | `Array` | `Int` | none |
| `(int, string)` | `Tuple2` | `Int`, `String` | none |
| `Dictionary<string, int>` | `Array` | `Tuple2` of (`String`, `Int`) | none |
| `Person[]` | `Array` | the schema of `Person` | none |
| `Person` | `NullableRecord` | none | 1 |

Schema arguments are schemas themselves, so they nest. The schema of `Dictionary<string, int>` is an `Array` schema whose only argument is a `Tuple2` schema, which has the arguments `String` and `Int`. See [the header format](format.md#header) for how a schema is written in a message.

Members only exist for records and unions. A member is a member ID and a schema. For a record, the ID comes from `[BonMember]` and the schema is the schema of the member's type. For a union, the ID comes from `[BonDerivedType]` and the schema is the record schema of the implementation. With these types:

```cs
[BonObject]
class Person
{
    [BonMember(1)] public int Age { get; set; }
    [BonMember(2)] public string? Name { get; set; }
    [BonMember(3)] public List<int>? Scores { get; set; }
}

[BonObject]
[BonDerivedType(1, typeof(Cat))]
[BonDerivedType(2, typeof(Dog))]
interface IAnimal { }
```

the schemas of `Person` and `IAnimal` are:

| Schema | Layout ID | Members (ID: schema) |
| --- | --- | --- |
| `Person` (`NullableRecord`) | 1 | `1: Int`, `2: String`, `3: Array` of `Int` |
| `IAnimal` (`Union`) | 4 | `1: Record` with the layout of `Cat` (2), `2: Record` with the layout of `Dog` (3) |

The members of layout 1 are what is saved in the layout file. The members of a schema that refers to layout 1 are always these three, which is why two schemas with the same layout ID never need their members compared. The schema of `Cat`, in turn, has its own layout (2) with its own members.

### The stores

While the serializer is created, three classes keep track of the schemas and layouts:

| Class | Contents |
| --- | --- |
| `LayoutStore` | All known layouts, in an array. The layout with ID `n` is at index `n - 1`. IDs must be added consecutively. For each layout it also contains a record, nullable record and union schema, so that reading the schema at the start of a message does not have to create them. |
| `LayoutFileConnection` | The connection to the `ILayoutFile`: the entity tag of the data that was loaded, and the number of bytes that were read. |
| `SchemaStore` | One schema per type, used when serializing. It is only filled from the native types and the source generation context. Schemas read from the layout file or from a message are never added here, because there is no type information in them. |

## What happens in `CreateAsync`

`SchemaLoader.RunAsync` runs the following steps. If the last step fails because someone else appended to the layout file in the meantime, everything is cleared and the steps run again. After three attempts it throws an `IOException`.

1. **Native schemas.** `SchemaStore.AddNativeSchemas` links every [native type](serialization-internals.md#native-writers) to its schema. With the option `writeGuidAsByteArray` of `CreateAsync` the schema of a `Guid` is that of a `byte[]`.
2. **Load the layouts from the layout file.** `LayoutFileConnection.LoadLayoutsAsync` downloads the layout file, remembers its entity tag and reads the layouts with a `LayoutReader`. See [below](#reading-layouts).
3. **Load the schemas of the source generation context.** The generated `LoadSchemas` method creates the schemas and calls `OnSchemaLoaded` for each of them. See [below](#schemas-from-the-source-generator).
4. **Link every generated custom schema to a layout.** Either an existing layout from the layout file, or a new one. See [groups of layouts](#groups-of-layouts). The schema receives the ID of that layout, see [temporary layout IDs](#temporary-layout-ids).
5. **Save the new layouts.** If step 4 created any new layouts, `LayoutFileConnection.TrySaveAsync` appends them to the layout file, but only if the entity tag has not changed since step 2. `BonSerializer.FoundNewLayouts` is true if there was something to save.

After this, `CreateAsync` registers the native writers and readers and the generated ones, see [how serialization works](serialization-internals.md#where-writers-come-from). `BonSerializer.Create`, which does not need a layout file, [does almost the same](self-contained-messages.md#creating-the-serializer).

### Reading layouts

`LayoutReader` reads layouts from the layout file, but also the schema in a message header. A layout lists its members, and each member has a schema that can refer to other layouts by ID. Layouts can refer to each other, and a layout can refer to itself. A layout can also refer to a layout that comes later in the layout file. Therefore:

- A schema that refers to a layout is created without members and remembered. When the whole layout file has been read, all remembered schemas receive the members of their layouts. If a layout does not exist, `Unknown layout ID n.` is thrown. The header of a [self-contained message](self-contained-messages.md) contains its own layouts and is read in the same way. (Any other message header is different: all layouts that it refers to must already be known, otherwise `No layout with ID n found.` is thrown.)
- The layouts that are read are not added to the `LayoutStore` until all of them have been read. A layout file that turns out to be corrupt leaves the store untouched, and other threads never see layouts that are later discarded.
- The IDs must be 1, 2, 3, ... in order. The timestamp of a batch is read and ignored.

Reading is incremental. `LayoutFileConnection` remembers how many bytes it has read, and on a later call (`LoadLatestLayoutsAsync`) it still downloads the whole layout file, but it only reads the part after that position. It throws if the layout file has become smaller. This works because the layout file is append-only.

### Schemas from the source generator

The generated `LoadSchemas` method creates a schema for every type that the generator found, except the native ones. Not only the `[BonObject]` types: also every array, tuple and generic type that occurs inside them, and both the nullable and non-nullable forms. The schemas are described by a list of numbers and not by code:

```cs
// Per schema: the schema type, the layout ID, the number of members, and for each member its ID and schema.
var schemas = Schema.CreateMany([
2, -1, 3, 1, -4, 2, -9, 3, 1, // 0: Person
2, -2, 1, 1, -4, // 1: Address
]);

onSchemaLoaded(typeof(Person), schemas[0]);
onSchemaLoaded(typeof(Address), schemas[1]);
```

Here `Person` is a nullable record (2) with the temporary layout ID -1 and 3 members: member 1 is a `string` (-4), member 2 is an `int` (-9) and member 3 is an `Address` (1, the index of its schema). So a native schema is written as minus its `SchemaType`. The example leaves out the non-nullable forms of both classes. The JIT compiler has nothing to do for this list, while it would need a lot of time for code that creates the schemas one by one. That time would be spent when the first serializer is created.

1. `Schema.CreateMany` creates an empty schema for each line.
2. It then fills in the schema arguments and members. This is how recursive and mutually recursive types are possible: the schemas can refer to each other in a cycle, and no schema has to be created before the one that refers to it.
3. The generated code calls `onSchemaLoaded(typeof(...), schema)` for records, unions and enums only. Arrays and tuples are not pushed, because they can be created later, when needed, and they have no layout to save.

`OnSchemaLoaded` adds the schema to the `SchemaStore`. Enums are added for that reason only: the store has to know how to go from the enum type to its schema. Records and unions (the custom schemas) are also collected in a list, and are linked to a layout in step 4, when all of them are known.

With the option `writeGuidAsByteArray`, `OnSchemaLoaded` also replaces the `Guid` schema by that of a `byte[]` in the members of the custom schemas. This happens before step 4, so the layouts contain the replaced schemas. The readers and writers do not depend on the option, because the body is the same.

For records `OnSchemaLoaded` also runs the `MemberAccessChecker`. The compiler does not show the generator the inaccessible members of other projects, so the generator cannot report a `[BonMember]` on such a member. The checker finds these members with reflection, and throws if there is one. It skips types that are declared in the assembly of the context, because the generator sees all members of those types. It also skips types from assemblies that do not reference Bon. This happens before step 5, so no wrong layouts are saved.

## Temporary layout IDs

The layouts from the layout file already have their real IDs, because the IDs are stored in the layout file. The schemas that the generated code creates do not. A generated schema only receives a real ID in step 4: the ID of an existing layout if the layout file has one for the same type, otherwise the next free ID. Step 4 needs all generated schemas, so at the moment the schemas are created, none of them has a real ID yet. Still, the generated schemas must be told apart, because a schema refers to other schemas by layout ID (see the next section). So the generator gives every custom schema a temporary, **negative** ID (bookmark 458282233): minus the generator's ID for the type (the same one as in `Write1` and `Read1`, see [serialization](serialization-internals.md#generated-writers)).

- The ID is based on the non-nullable form of the type. A type can have two schemas, a nullable and a non-nullable one (a struct `Person` and `Person?`, or a class `Person` and `NotNull<Person>`, which is how the generator names the non-nullable form of a class). They are separate schema objects with the same temporary ID, and they always end up with the same layout.
- The real IDs are positive. `OnSchemaLoaded` throws if a generated schema does not have a negative ID.
- Step 4 first divides all schemas and layouts into [groups](#groups-of-layouts), and only then writes the real IDs into the schemas. The groups are found by following the IDs, so the IDs must not change while that happens.

After step 4 no generated schema has a negative ID anymore. Negative IDs are also used for the layouts of [self-contained messages](self-contained-messages.md#negative-layout-ids).

## Groups of layouts

Step 4 has to find, for every generated custom schema, the layout in the layout file that describes the same type, if there is one. Names never take part, and a layout has no schema type, so "the same type" means: the same member IDs with the same member schemas, all the way down. Types that are the same in this sense share one layout. This also holds for recursive types, and that is the difficult part. A comparison that walks the members and stops when it sees a schema for the second time does not work. The generator has one schema per type, while the layout file has one layout per group of equal types. Take two types that refer to each other:

```cs
[BonObject] class A { [BonMember(1)] public B? Other { get; set; } }
[BonObject] class B { [BonMember(1)] public A? Other { get; set; } }
```

`A` and `B` have the same structure (one member with ID 1, of a nullable record type), so in the layout file they share one layout. That layout has one member, and the schema of that member refers to the layout itself. Following the members of this layout leads back to it after 1 step. The schemas of the generator are separate for `A` and `B`, so following the members leads from the schema of `A` to the schema of `B` and back after 2 steps. A walk that stops at the first schema it sees twice sees a cycle of length 1 on one side and a cycle of length 2 on the other, and decides that they are different.

[`LayoutGrouper`](../Bon.Serializer/Schemas/LayoutGrouper.cs) avoids this by never walking. It works with **nodes**: every layout from the layout file and every generated custom schema is a node. A node has a layout ID (real for a layout, temporary for a generated schema) and a list of members. The schema of a member can refer to another node by its layout ID, or to the node itself if the type is recursive. The generated schemas of a nullable and a non-nullable form of a type have the same temporary ID, so together they are one node. The grouper divides all nodes into **groups** of nodes that describe the same type, by partition refinement:

1. All nodes start in one group.
2. In every round, a node gets a *signature*: its current group, and for each member the member ID and the member schema. A member schema is written as its schema type, then its schema arguments, and for a custom schema the current group of the layout that it refers to. Names do not take part, and nullability does, because `Record` and `NullableRecord` are different schema types.
3. Nodes with the same signature form a new group. If this did not split any group, the groups are final. Otherwise another round follows. The current group is part of the signature, so a round can only split groups, and at most as many rounds are needed as there are nodes.

Two nodes end up in the same group exactly when their members stay the same however far you follow them, with any recursion, of any length.

`SchemaLoader.FindLayouts` then links each generated schema to the layout of its group that is already in the layout file, or, if there are several (see below), to the one with the lowest ID. If the layout file has no layout in that group, one is created with the next free ID and queued for saving. The groups are computed again every time a serializer is created. They are not stored.

A layout file can contain several layouts that are in the same group. These duplicates are harmless. Messages that were written with the layout with the higher ID are read by the general deserializer, not by the generated reader.

Groups are only needed during `CreateAsync`, to connect the schemas of the generator to the layouts of the layout file. They are not used when messages are read or written. For that, layout IDs are enough.

## Loading new layouts while running

`LoadLatestLayoutsAsync` asks the layout file for its entity tag and returns if it is the same as before. Otherwise it takes a lock, checks the tag again, and calls `LoadLayoutsAsync`, which only reads the new bytes (see [reading layouts](#reading-layouts)). This only adds layouts to the `LayoutStore`. The `SchemaStore` is not touched, because it is only filled while the serializer is created.
