using System.Globalization;
using Bon.Benchmarks.Report;

namespace Bon.Benchmarks.Comparison;

/// <summary>
/// A small set of benchmarks that together cover the code that matters most for the performance.
/// They are used by <see cref="CompareCommand"/>, which requires that every benchmark returns an object.
/// 
/// Every call uses the next of the different values of <see cref="ValueCycle.CreateValues"/>, see <see cref="ValueCycle{T}"/>.
/// 
/// The collections have 1000 elements. With many more elements the garbage collector dominates the results and makes them unreliable.
/// </summary>
[MemoryDiagnoser]
public class CoreBenchmarks
{
    private const int N = 1000;

    private Random _random = null!;
    private readonly MemoryStream[] _outputs = CreateOutputs();
    private int _outputIndex;
    private BonSerializer _serializer = null!;
    private BonSerializer _selfContainedSerializer = null!;
    private ValueCycle<Person> _persons = null!;
    private ValueCycle<int[]> _ints = null!;
    private ValueCycle<int?[]> _nullableInts = null!;
    private ValueCycle<double?[]> _nullableDoubles = null!;
    private ValueCycle<Profile[]> _profiles = null!;
    private ValueCycle<Visit[]> _visits = null!;
    private ValueCycle<string[]> _strings = null!;
    private ValueCycle<NumberStruct[]> _structs = null!;
    private ValueCycle<Product[]> _products = null!;
    private ValueCycle<Guid[]> _guids = null!;
    private ValueCycle<decimal[]> _decimals = null!;

    private ValueCycle<MemoryStream> _personsData = null!;
    private ValueCycle<byte[]> _personsBytes = null!;
    private ValueCycle<byte[]> _selfContainedPersonsBytes = null!;
    private ValueCycle<(MemoryStream Inner, NotSeekableStream Stream)> _notSeekablePersonsData = null!;
    private FileStream _personsFile = null!;
    private ValueCycle<bool> _isStartOfPersonsFile = null!;
    private ValueCycle<MemoryStream> _intsData = null!;
    private ValueCycle<MemoryStream> _nullableIntsData = null!;
    private ValueCycle<MemoryStream> _nullableDoublesData = null!;
    private ValueCycle<MemoryStream> _profilesData = null!;
    private ValueCycle<MemoryStream> _visitsData = null!;
    private ValueCycle<MemoryStream> _stringsData = null!;
    private ValueCycle<MemoryStream> _numberStringsData = null!;
    private ValueCycle<MemoryStream> _dateTimeStringsData = null!;
    private ValueCycle<MemoryStream> _structsData = null!;
    private ValueCycle<MemoryStream> _objectsData = null!;
    private ValueCycle<MemoryStream> _productsData = null!;
    private ValueCycle<MemoryStream> _dictionariesData = null!;
    private ValueCycle<MemoryStream> _shapesData = null!;
    private ValueCycle<MemoryStream> _oldItemsData = null!;
    private ValueCycle<MemoryStream> _guidsData = null!;
    private ValueCycle<MemoryStream> _decimalsData = null!;
    private ValueCycle<MemoryStream> _documentsData = null!;

    [GlobalSetup]
    public async Task Setup()
    {
        _serializer = await BonSerializer.CreateAsync(new BonSerializerContext(), new InMemoryLayoutFile());
        _selfContainedSerializer = BonSerializer.Create(new BonSerializerContext());

        var persons = CreateValues(CreatePerson);
        _persons = new(persons);
        _personsData = new([.. persons.Select(Serialize)]);
        _personsBytes = new([.. persons.Select(person => _serializer.Serialize(person))]);
        _selfContainedPersonsBytes = new([.. persons.Select(person => _selfContainedSerializer.Serialize(person))]);
        _notSeekablePersonsData = new([.. persons.Select(Serialize).Select(stream => (stream, new NotSeekableStream(stream)))]);
        _personsFile = CreatePersonsFile(persons);
        _isStartOfPersonsFile = new([.. persons.Select((_, i) => i == 0)]);

        (_ints, _intsData) = Create(() => _random.Next());
        (_nullableInts, _nullableIntsData) = Create(CreateNullableInt);
        (_nullableDoubles, _nullableDoublesData) = Create(() => _random.Next(4) == 0 ? (double?)null : _random.NextDouble());
        (_profiles, _profilesData) = Create(() => new Profile { Age = CreateNullableInt(), Score = CreateNullableInt(), LastLogin = CreateNullableInt() });
        (_visits, _visitsData) = Create(CreateVisit);
        (_strings, _stringsData) = Create(CreateString);
        (_, _numberStringsData) = Create(() => _random.Next().ToString(CultureInfo.InvariantCulture));
        (_, _dateTimeStringsData) = Create(() => DateTime.UnixEpoch.AddSeconds(_random.Next()).ToString("o", CultureInfo.InvariantCulture));
        (_structs, _structsData) = Create(CreateStruct);
        (_, _objectsData) = Create(() => new WithTwoInts { Int1 = _random.Next(), Int2 = _random.Next() });
        (_products, _productsData) = Create(CreateProduct);
        _dictionariesData = new([.. CreateValues(() => Enumerable.Range(0, N).ToDictionary(i => i, _ => _random.Next())).Select(Serialize)]);
        (_, _shapesData) = Create(CreateShape);
        (_, _oldItemsData) = Create(() => new OldItem { A = _random.Next(), B = _random.Next() });
        (_guids, _guidsData) = Create(CreateGuid);
        (_decimals, _decimalsData) = Create(() => _random.Next() / 100m);
        (_, _documentsData) = Create(() => new Document { Id = _random.Next(), Title = CreateString(), Numbers = 20.CreateValues(_random.Next) });
    }

    /// <summary>
    /// Creates arrays with <see cref="N"/> elements, and the messages that contain them.
    /// </summary>
    private (ValueCycle<T[]> Values, ValueCycle<MemoryStream> Data) Create<T>(Func<T> createElement)
    {
        var values = CreateValues(() => N.CreateValues(createElement));
        return (new(values), new([.. values.Select(Serialize)]));
    }

    /// <summary>
    /// The number of values can differ between two versions of Bon. So the random numbers start again for every type, because otherwise
    /// all types after it would get different values, and <see cref="CompareCommand"/> would show differences that do not exist.
    /// </summary>
    private T[] CreateValues<T>(Func<T> createValue)
    {
        _random = new(1);
        return ValueCycle.CreateValues(_serializer, createValue);
    }

    // The fixed costs of a message, such as finding the deserializer, are only visible in the benchmarks with a single object.

    [Benchmark]
    public Person ReadSingleObject() => Deserialize<Person>(_personsData);

    [Benchmark]
    public Person ReadFromBytes() => _serializer.Deserialize<Person>(_personsBytes.Next())!;

    [Benchmark]
    public Person ReadSelfContained() => _selfContainedSerializer.Deserialize<Person>(_selfContainedPersonsBytes.Next())!;

    /// <summary>
    /// The message does not start with the header that this serializer writes, so the deserializer has to be looked up by the header.
    /// </summary>
    [Benchmark]
    public Person ReadSelfContainedByOther() => _serializer.Deserialize<Person>(_selfContainedPersonsBytes.Next())!;

    /// <summary>
    /// Such a stream needs its own code, because never more bytes can be read from it than needed.
    /// </summary>
    [Benchmark]
    public Person ReadNotSeekable()
    {
        var (inner, stream) = _notSeekablePersonsData.Next();
        inner.Position = 0;

        return _serializer.Deserialize<Person>(stream)!;
    }

    /// <summary>
    /// Reads the next message from a file with many small messages. This is slow if so many bytes are read ahead that the
    /// <see cref="FileStream"/> cannot use its own buffer.
    /// </summary>
    [Benchmark]
    public Person ReadFromFile()
    {
        if (_isStartOfPersonsFile.Next())
        {
            _personsFile.Position = 0;
        }

        return _serializer.Deserialize<Person>(_personsFile)!;
    }

    [Benchmark]
    public int[] ReadInts() => Deserialize<int[]>(_intsData);

    [Benchmark]
    public int?[] ReadNullableInts() => Deserialize<int?[]>(_nullableIntsData);

    [Benchmark]
    public double?[] ReadNullableDoubles() => Deserialize<double?[]>(_nullableDoublesData);

    [Benchmark]
    public Profile[] ReadNullableMembers() => Deserialize<Profile[]>(_profilesData);

    /// <summary>
    /// The nullable numbers of the other benchmarks take up at most three bytes. These take up five or nine bytes.
    /// </summary>
    [Benchmark]
    public Visit[] ReadLargeNullables() => Deserialize<Visit[]>(_visitsData);

    [Benchmark]
    public string[] ReadStrings() => Deserialize<string[]>(_stringsData);

    [Benchmark]
    public int[] ReadStringsAsInts() => Deserialize<int[]>(_numberStringsData);

    [Benchmark]
    public DateTime[] ReadStringsAsDateTimes() => Deserialize<DateTime[]>(_dateTimeStringsData);

    [Benchmark]
    public NumberStruct[] ReadStructs() => Deserialize<NumberStruct[]>(_structsData);

    [Benchmark]
    public WithTwoInts[] ReadObjects() => Deserialize<WithTwoInts[]>(_objectsData);

    [Benchmark]
    public Product[] ReadNestedArrays() => Deserialize<Product[]>(_productsData);

    [Benchmark]
    public Dictionary<int, int> ReadDictionary() => Deserialize<Dictionary<int, int>>(_dictionariesData);

    [Benchmark]
    public IShape[] ReadUnions() => Deserialize<IShape[]>(_shapesData);

    [Benchmark]
    public SameItem[] ReadOtherSchema() => Deserialize<SameItem[]>(_oldItemsData);

    /// <summary>
    /// The message does not contain all members. The others have an init accessor, which C# does not allow to be called after the object
    /// was created. So the generated code sets them with UnsafeAccessor methods.
    /// </summary>
    [Benchmark]
    public ItemWithNewMember[] ReadMissingMembers() => Deserialize<ItemWithNewMember[]>(_oldItemsData);

    [Benchmark]
    public DocumentId[] ReadRemovedMembers() => Deserialize<DocumentId[]>(_documentsData);

    [Benchmark]
    public Guid[] ReadGuids() => Deserialize<Guid[]>(_guidsData);

    [Benchmark]
    public decimal[] ReadDecimals() => Deserialize<decimal[]>(_decimalsData);

    [Benchmark]
    public Stream WriteSingleObject() => Write(_persons);

    [Benchmark]
    public byte[] WriteToBytes() => _serializer.Serialize(_persons.Next());

    [Benchmark]
    public byte[] WriteSelfContained() => _selfContainedSerializer.Serialize(_persons.Next());

    [Benchmark]
    public Stream WriteInts() => Write(_ints);

    [Benchmark]
    public Stream WriteNullableInts() => Write(_nullableInts);

    [Benchmark]
    public Stream WriteNullableDoubles() => Write(_nullableDoubles);

    [Benchmark]
    public Stream WriteNullableMembers() => Write(_profiles);

    [Benchmark]
    public Stream WriteLargeNullables() => Write(_visits);

    [Benchmark]
    public Stream WriteStrings() => Write(_strings);

    [Benchmark]
    public Stream WriteStructs() => Write(_structs);

    [Benchmark]
    public Stream WriteNestedArrays() => Write(_products);

    [Benchmark]
    public Stream WriteGuids() => Write(_guids);

    [Benchmark]
    public Stream WriteDecimals() => Write(_decimals);

    private Stream Write<T>(ValueCycle<T> values)
    {
        var output = _outputs[_outputIndex++ % _outputs.Length];
        output.Position = 0;
        _serializer.Serialize(output, values.Next());

        return output;
    }

    /// <summary>
    /// Copying the buffer of the writer to the output is faster if the addresses of both are equal modulo 32. That makes
    /// <see cref="WriteInts"/> about 10% faster. Whether they are equal depends on everything that was allocated before, so an unrelated
    /// change can make a difference in all processes of one version. Therefore the benchmarks alternate between outputs with all
    /// possible positions modulo 32. An array always starts at a multiple of 8, so exactly one of the four outputs matches the buffer.
    /// That is only certain for a message that fits in the buffer, such as that of <see cref="WriteInts"/>. The next blocks of a larger
    /// message can start at any position, but there the copying takes too little of the time to matter.
    /// The positions modulo 4096 are almost the same for all outputs. That is fine, because they hardly affect the time.
    /// </summary>
    private static MemoryStream[] CreateOutputs()
    {
        const int Count = 4;
        const int Size = 1 << 17;

        // The positions relative to each other are only fixed inside a single array.
        var bytes = new byte[Count * (Size + 8)];

        return [.. Enumerable.Range(0, Count).Select(i => new MemoryStream(bytes, i * (Size + 8), Size))];
    }

    private MemoryStream Serialize<T>(T value)
    {
        var stream = new MemoryStream();
        _serializer.Serialize(stream, value);

        return stream;
    }

    /// <summary>
    /// The file is deleted when the process ends. It is read-only, because otherwise getting its length takes most of the time.
    /// </summary>
    private FileStream CreatePersonsFile(Person[] persons)
    {
        var path = Path.GetTempFileName();

        using (var file = File.Create(path))
        {
            foreach (var person in persons)
            {
                _serializer.Serialize(file, person);
            }
        }

        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.DeleteOnClose);
    }

    private T Deserialize<T>(ValueCycle<MemoryStream> messages)
    {
        var stream = messages.Next();
        stream.Position = 0;

        return _serializer.Deserialize<T>(stream)!;
    }

    private Person CreatePerson() =>
        new(CreateString(), CreateString(), DateTime.UnixEpoch, DateTime.UnixEpoch, _random.Next(), _random.Next());

    private int? CreateNullableInt() => _random.Next(4) == 0 ? null : _random.Next(10_000);

    private Visit CreateVisit() => new() { Start = CreateNullableDateTime(), End = CreateNullableDateTime(), VisitorId = _random.Next(4) == 0 ? null : _random.Next() };

    private DateTime? CreateNullableDateTime() => _random.Next(4) == 0 ? null : DateTime.UnixEpoch.AddSeconds(_random.Next());

    private string CreateString() => new('a', _random.Next(1, 20));

    private Guid CreateGuid()
    {
        var bytes = new byte[16];
        _random.NextBytes(bytes);

        return new Guid(bytes);
    }

    private NumberStruct CreateStruct() =>
        new(_random.NextInt64(), _random.Next(), (short)_random.Next(), (byte)_random.Next(), _random.Next(2) == 0);

    private Product CreateProduct() => new(
        _random.Next(),
        _random.Next(1, 10).CreateValues(_random.Next),
        _random.Next(1, 10).CreateValues(() => new Feature(_random.Next(), _random.NextSingle())));

    private IShape CreateShape() =>
        _random.Next(2) == 0 ? new Circle(_random.Next()) : new Rectangle(_random.Next(), _random.Next());
}

[BonObject]
public sealed record class Person(
    [property: BonMember(1)] string String1,
    [property: BonMember(2)] string String2,
    [property: BonMember(3)] DateTime DateTime1,
    [property: BonMember(4)] DateTime DateTime2,
    [property: BonMember(5)] int Int1,
    [property: BonMember(6)] int Int2);

[BonObject]
public readonly record struct NumberStruct(
    [property: BonMember(1)] long Long,
    [property: BonMember(2)] int Int,
    [property: BonMember(3)] short Short,
    [property: BonMember(4)] byte Byte,
    [property: BonMember(5)] bool Bool);

[BonObject]
public sealed class WithTwoInts
{
    [BonMember(1)] public required int Int1 { get; init; }
    [BonMember(2)] public required int Int2 { get; init; }
}

[BonObject]
public sealed record class Product(
    [property: BonMember(1)] int Int,
    [property: BonMember(2)] int[] IntArray,
    [property: BonMember(3)] Feature[] Features);

[BonObject]
public readonly record struct Feature([property: BonMember(1)] int Int, [property: BonMember(2)] float Float);

[BonObject]
public sealed class OldItem
{
    [BonMember(1)] public int A { get; set; }
    [BonMember(2)] public int B { get; set; }
}

// The member type differs from that of OldItem, so that this is read with another schema.
[BonObject]
public sealed class SameItem
{
    [BonMember(1)] public long A { get; set; }
    [BonMember(2)] public long B { get; set; }
}

[BonObject]
public sealed class ItemWithNewMember
{
    [BonMember(1)] public int A { get; init; }
    [BonMember(2)] public int B { get; init; }
    [BonMember(3)] public int C { get; init; } = 3;
}

[BonObject]
[BonDerivedType(1, typeof(Circle))]
[BonDerivedType(2, typeof(Rectangle))]
public interface IShape;

[BonObject]
public sealed record class Circle([property: BonMember(1)] int Radius) : IShape;

[BonObject]
public sealed record class Rectangle([property: BonMember(1)] int Width, [property: BonMember(2)] int Height) : IShape;

[BonObject]
public sealed class Visit
{
    [BonMember(1)] public DateTime? Start { get; set; }
    [BonMember(2)] public DateTime? End { get; set; }
    [BonMember(3)] public int? VisitorId { get; set; }
}

[BonObject]
public sealed class Document
{
    [BonMember(1)] public int Id { get; set; }
    [BonMember(2)] public string Title { get; set; } = "";
    [BonMember(3)] public int[] Numbers { get; set; } = [];
}

/// <summary>
/// A <see cref="Document"/> without most of its members.
/// </summary>
[BonObject]
public sealed class DocumentId
{
    [BonMember(1)] public int Id { get; set; }
}
