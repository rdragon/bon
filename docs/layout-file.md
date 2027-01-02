# The layout file

Bon messages do not contain member names or type information. Instead, the header of a message refers to a **layout** by number. A layout is the list of members of a type: for each member its ID and its type. All layouts are kept in one persistent store that Bon calls the *layout file*.

This page explains how the layout file works, how to store it, and what to keep in mind when you run several applications or versions against it. You can also work [without a layout file](#without-a-layout-file).

## How it works

`BonSerializer.CreateAsync(context, layoutFile)` does the following:

1. Loads all layouts that are already in the layout file.
2. Looks at the types in your context and compares their *structure* (member IDs and member types, never names) to the known layouts.
3. Appends a new layout to the layout file for every structure that is not yet known. `serializer.FoundNewLayouts` tells you whether this happened.

From then on, serializing a type writes the ID of its layout in the header, and deserializing reads the layout belonging to the ID in the message header. Because the data of old layouts stays in the file, old messages remain readable by the current code, see [Evolving your types](evolving-types.md).

Things to know:

- The layout file is **append-only**. Layouts are never changed or removed, and their IDs (1, 2, 3, ...) are permanent.
- Types with the same structure share a layout. Renaming a type or a member does not create a new layout. Changing member IDs or member types does.
- Without the layout file you cannot read messages that contain your own types (a message with only a number or a string, for example, does not need it). **Treat the file like a database: back it up, never edit it by hand, and never replace it with an older copy.**
- The contents stay in memory for as long as the serializer lives. Create the serializer once (for example as a singleton) and reuse it.

## Choosing a storage

The storage is an object that implements `ILayoutFile`. Three implementations are included.

### `FileSystemLayoutFile`

Stores the layout file as a file on disk. Good for development and for applications that run as a single process.

```cs
var layoutFile = new FileSystemLayoutFile();                          // file "layouts" in the current directory
var layoutFile = new FileSystemLayoutFile(@"C:\data\myapp.layouts");      // explicit path
var layoutFile = new FileSystemLayoutFile("layouts", readOnly: true);     // never write
```

- The default path `layouts` is relative to the *working directory*, which is not necessarily the folder of your executable. Use an absolute path in services.
- The file is created automatically when it does not exist, unless `readOnly` is `true`.
- The file is opened and read synchronously, because that is faster for a small file. So `CreateAsync` blocks the current thread for a moment.
- With `readOnly: true` an `InvalidOperationException` ("This layout file is read only.") is thrown if the context contains structures that are not yet in the file. This is a good way to guarantee that production never changes the file: generate the file in development or on a build server, and deploy it with the application.
- The file can be read by multiple callers and processes at the same time, but it is opened exclusively while layouts are added. Opening the file while another process adds layouts, or adding layouts while another process reads the file, throws an `IOException`. So the file is not meant to be shared by processes that run at the same time, unless they all use `readOnly: true`. Then the file is only opened for reading, and no write permission is needed.

### `AzureLayoutFile`

Stores the layout file in Azure Blob Storage, so that multiple services and instances can share it. It is in the `Bon.Azure` package, which you add next to the `Bon` package.

```cs
using Bon.Azure;

var layoutFile = new AzureLayoutFile(connectionString, container: "bon", folder: "myapp");
```

- The container must exist. The layout file is an append blob named `<folder>/main`.
- After every successful update a copy is saved as `<folder>/history/<year>/<timestamp>`, so you can go back. If making the copy fails, the update itself still succeeds, and the copy of the next update contains everything.
- Multiple writers are safe, see [Concurrency](#concurrency).

### `InMemoryLayoutFile`

Keeps the layouts in memory. Meant for unit tests. Nothing is persisted, so messages cannot be read after the process ends. If you do not want to store a layout file, write [self-contained messages](self-contained-messages.md) instead.

### Your own storage

Implement `ILayoutFile` (namespace `Bon.Serializer.Schemas`) to use a database, S3, or anything else. Three methods are needed:

| Method | Contract |
| --- | --- |
| `Task<EntityTag> GetEntityTagAsync()` | Returns the current entity tag of the data. Must work when the storage is still empty. |
| `Task<EntityTag> LoadToAsync(Stream stream)` | Copies the complete contents to the stream and returns the entity tag of what was copied. |
| `Task<EntityTag?> TryAppendAsync(Stream stream, EntityTag entityTag)` | Appends the stream, **only if** the current entity tag equals `entityTag`. Returns the new entity tag, or `null` if the tags did not match. The compare and the append must be atomic. |

An entity tag is an opaque string (an ETag, a version number, a hash) that changes whenever the data changes.

## Concurrency

Several applications may start at the same time and all discover the same new layout. The entity tag makes sure it is only saved once: an append only succeeds if nobody else has appended since the data was loaded. If it fails, the serializer reloads the file and tries again. After three failed attempts `CreateAsync` throws an `IOException`.

## Running multiple applications or versions

Every application that reads or writes your messages must use the **same** layout file. When one application writes a message with a layout that another application has not loaded yet (for example, because it was created by a newer version after the other application started), reading it fails with `LayoutNotFoundException: No layout with ID n found.`

To pick up layouts that other processes have added, call:

```cs
await serializer.LoadLatestLayoutsAsync();
```

This first asks the storage only for the entity tag and does nothing if it has not changed, so it is cheap to call. Reasonable moments are: when reading a message gives a `LayoutNotFoundException`, on a timer, or before you call `Describe`. Several callers can call it at the same time. If you read the message again from a stream, first restore the position that the stream had before the message.

Practical advice:

- **Old and new versions can exchange messages in both directions.** An old application can read messages written by a new version, as soon as it has loaded the new layouts. It ignores the members it does not know. See [Evolving your types](evolving-types.md).
- **Do not keep the layout file in source control** if multiple branches can add layouts. Layout IDs are assigned one after the other, so two branches would assign the same ID to different layouts. Use one shared storage instead, or generate the file at build time and deploy it read-only.
- Use `serializer.LayoutCount` and `serializer.DescribeKnownLayouts()` to see what the serializer knows and which of your types use each layout.

## Without a layout file

`BonSerializer.Create(new BonSerializerContext())` returns a serializer that does not need a layout file. Every message that it writes starts with the layouts that are needed to read it, so the messages are larger. See [Self-contained messages](self-contained-messages.md).

## Looking inside the file

`BonSerializer.DescribeLayouts` returns the layouts in a layout file as C# classes, without needing a context. This is handy to check what is in a production file:

```cs
Console.WriteLine(BonSerializer.DescribeLayouts(File.ReadAllBytes("layouts")));
```

The output looks like this (names are generated, the real names are not stored in the file):

```
class Layout_1(
    int Member_1
);
```

See [Troubleshooting](troubleshooting.md#inspecting-messages) for the other describe methods, and [the BON format](format.md#the-layout-file) for the byte layout of the file. For contributors, [how schemas and layouts are loaded](schema-loading-internals.md) describes what `CreateAsync` does in detail.
