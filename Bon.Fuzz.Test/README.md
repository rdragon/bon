# Fuzz tests

These tests check that values survive a round trip, also if the type has changed between writing and reading. They use random types and random values, so they find combinations that nobody thought of.

## How it works

For every seed:

1. `RandomTypes` creates the C# code of random types. Every type has two versions, A and B.
2. `TypeCompiler` runs the source generator on this code and compiles it in memory.
3. `RandomValues` creates two values for each version of every type, and for collections and tuples of these types.
4. `TypePair` writes the values and reads them as both versions.
5. `Expectation` checks the results. It is a separate implementation of the rules in [evolving-types.md](../docs/evolving-types.md) and does not use the code of Bon.

### The types

Every seed gives 40 classes and structs, 6 interfaces, 6 enums and a generic record. The classes and structs have 0 to 20 members, declared in a random order, as a record, with setters, with `init`, as fields, or with a constructor. Some members are inherited, some have an initializer, and some types refer to themselves. The members have all [supported types](../docs/defining-types.md#supported-types), also nested, such as a list of tuples with a dictionary.

Version B of a type is a copy of version A with some of these changes:

| Part | Changes |
| --- | --- |
| Class or struct | Members are removed and added, and are declared in another order and in another way. A class becomes a struct, or the other way around. Sometimes only the last member is kept, so that everything before it has to be skipped. |
| Interface | An implementation is removed or added. |
| Integer, enum | Any integer type, or a `string`. As a dictionary key or set element, an integer only becomes a larger type and an enum its underlying type, because different keys could otherwise become the same key. |
| Other simple types | `float` to `double`, or `DateTime` to `DateTimeOffset`. |
| Value type | Nullable becomes non-nullable, or the other way around. |
| Collection | Another collection type, such as `List<T>` to `T[]`, or a dictionary to a list of tuples or `KeyValuePair`s. The elements, keys and values change too. |
| Tuple | A tuple with two items becomes a `KeyValuePair`, or the other way around. The items change too. |
| Any member | An incompatible type, so that the member must keep its default. |

Messages of version B are also read as version A. This tests the opposite changes, such as an integer or a `string` that becomes an enum, or a `double` that becomes a `float`.

### The values

- Integers of every size, and numbers next to a power of two.
- `NaN`, infinity, negative zero, and the first and last date.
- Strings with 1 to 4 bytes per character, half surrogate pairs, and lengths around the limits in the code, such as 42, 127 and 16,384.
- Empty collections, collections that need more than one buffer, and `null` for everything that can be null, except the keys of a dictionary and the elements of a set.
- For an interface such as `IEnumerable<T>` also collections that Bon does not know, such as a `LinkedList<T>` or a sequence without a count.

### The checks

Every value is written by three serializers: with a layout file, with `WriteGuidAsByteArray`, and with self-contained messages. Several threads use them at the same time. For each message this is checked:

- It can be read as both versions from a `byte[]`, and as the other version from a stream that usually returns fewer bytes than were asked for.
- A self-contained message can also be read by a serializer that has another layout file and the option `MaxCollisions`.
- Writing to a stream and to an `IBufferWriter<byte>` gives the same bytes.
- It can be read from the middle of a larger array.
- Two messages after each other can be read from a `MemoryStream` and from slow streams with and without seeking, and no bytes are left.
- For some messages: `Describe` succeeds, and describes the message in the same way if it occurs twice after each other.
- For some messages: a truncated message throws an exception, and the next message can still be read.
- For messages smaller than 3000 bytes: if a few random bytes are changed, the message can be read, possibly with wrong values, or it throws one of the expected exceptions. It does not allocate a lot of memory, and the next message can still be read.

For every seed a serializer is also created with truncated layout files and with layout files in which a few bytes were changed. This must succeed or throw one of the expected exceptions as well.

"Can be read" means that `Expectation` compares every member and element with the value that was written, except for what is listed [below](#what-is-not-checked).

### Saved messages

`SavedMessagesTest` is different: it reads messages that were written by other versions of Bon, see [SavedMessages](SavedMessages/README.md).

## Running

A normal test run uses a few fixed seeds. Use random seeds for a longer time after a large change to the serializer or the source generator:

```powershell
$env:BON_FUZZ_SECONDS = 600
dotnet test Bon.Fuzz.Test -c Release --filter SeedsFromEnvironment
$env:BON_FUZZ_SECONDS = $null
```

To run all tests of Bon and then use random seeds for 10 minutes, for example before a release, run [test.ps1](../test.ps1). Windows does not allow scripts by default, and this command allows only this one:

```powershell
powershell -ExecutionPolicy Bypass -File test.ps1
```

## If a test fails

The message contains the seed, the path to the code of the types, and the member with the wrong value. For corrupt data it contains the data as Base64 instead of a member.

If the test run crashes or does not end, there is no such message. Then look for the newest files `bon-fuzz-<seed>-<process ID>.cs` in the directory for temporary files. They contain the types of the seeds that were running. A file is deleted when its seed succeeds, so files of earlier runs that failed or were stopped can still be there as well.

To run only one seed:

```powershell
$env:BON_FUZZ_SEED = 123
dotnet test Bon.Fuzz.Test -c Release --filter SeedsFromEnvironment
$env:BON_FUZZ_SEED = $null
```

Then find out which side is wrong. It can be a bug in Bon, but also in `Expectation`, or a conversion that the docs do not describe well. For a bug in Bon, add a small test to `Bon.Serializer.Test` as well. A seed gives other types as soon as `RandomTypes` changes, so it does not protect against the same bug forever.

## When to change these tests

- A new supported type: add it to `RandomTypes`, `RandomValues` and `Expectation`.
- A changed conversion rule: change `Expectation`.
- A changed format: add a directory to `SavedMessages`.

## What is not checked

- The result of converting text to a number, date or other type. Only that it does not throw an exception.
- Which elements remain if different elements of a set or keys of a dictionary become the same.
- Types in other projects, `OnDeserialized`, and required members.

`Bon.Serializer.Test` and `Bon.SourceGeneration.Test` contain tests for these.

Corrupt messages are not read from a stream that cannot seek, because these can [allocate a lot of memory](../docs/troubleshooting.md#untrusted-messages).
