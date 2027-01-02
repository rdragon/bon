using System.Text;

namespace Bon.Benchmarks.Report;

/// <summary>
/// The values that are used by the report. They are the same in every process.
/// </summary>
internal sealed class Scenarios(BonSerializer bon)
{
    /// <summary>
    /// The number of elements of most collections. With many more elements the garbage collector dominates the results.
    /// </summary>
    private const int N = 1000;

    /// <summary>
    /// The time to write 10,000 elements is not reliable: it can be 150 or 270 microseconds in the same process. The message is so large
    /// that it depends on when the garbage collector runs. That is accepted, because it affects both serializers.
    /// </summary>
    public static readonly int[] ScalingCounts = [1, 10, 100, 1000, 10_000];

    private static readonly string[] Words = "delta harbor violet summit copper meadow lantern orbit pepper willow anchor marble canyon ember".Split(' ');

    private readonly Random _random = new(1);
    private readonly ScenarioFactory _factory = new(bon);

    public IReadOnlyList<Scenario> CreateAll()
    {
        const string Objects = "Single objects";
        const string ObjectCollections = "Collections of objects";
        const string Numbers = "Collections of numbers";
        const string Text = "Text";
        const string OtherValues = "Collections of other values";
        const string Streams = "Streams";
        const string Optimized = "MessagePack with DotNetOptimized";

        var orders = CreateValues(() => CreateOrder(5));
        var orderArrays = CreateValues(() => 100.CreateValues(() => CreateOrder(_random.Next(1, 10))));
        var readingArrays = CreateArrays(CreateSensorReading);
        var guidArrays = CreateArrays(CreateGuid);
        var decimalArrays = CreateArrays(CreatePrice);
        var dateTimeArrays = CreateArrays(CreateDateTime);
        var optimized = MessagePackSerializerOptions.DotNetOptimized;

        return
        [
            _factory.Create(Objects, "Counters", "A class with 5 small integers", CreateValues(CreateCounters)),
            _factory.Create(Objects, "SensorReading", "A class with 6 numbers", CreateValues(CreateSensorReading)),
            _factory.Create(Objects, "Customer", "A class with text and a nested class", CreateValues(CreateCustomer)),
            _factory.Create(Objects, "Order", "An order with a customer and 5 lines", orders),
            _factory.Create(Objects, "Profile", "A class with nullable members, about half of them null", CreateValues(CreateProfile)),

            _factory.Create(ObjectCollections, "Order[100]", "Orders with 1 to 9 lines", orderArrays),
            _factory.Create(ObjectCollections, "SensorReading[1000]", "Classes with 6 numbers", readingArrays),
            _factory.Create(ObjectCollections, "Counters[1000]", "Classes with 5 small integers", CreateArrays(CreateCounters)),
            _factory.Create(ObjectCollections, "Vector[1000]", "Structs with 3 floats", CreateArrays(CreateVector)),
            _factory.Create(ObjectCollections, "IMessage[1000]", "Interfaces with 3 implementations", CreateArrays(CreateMessage)),
            _factory.Create(ObjectCollections, "Tree", "A tree with 1365 nodes, 4 children per node", CreateValues(() => CreateTree(5))),
            _factory.Create<OrderLine[], OrderLineV2[]>(ObjectCollections, "Other version [1000]", "Data of a type that has since lost a member and gained another", CreateArrays(CreateOrderLine)),

            _factory.Create(Numbers, "int[1000], small", "Numbers below 100", CreateArrays(() => _random.Next(100))),
            _factory.Create(Numbers, "int[1000], large", "Any positive number", CreateArrays(_random.Next)),
            _factory.Create(Numbers, "double[1000]", "Random numbers", CreateArrays(_random.NextDouble)),
            _factory.Create(Numbers, "byte[10000]", "Random bytes", CreateValues(() => CreateBytes(10_000))),
            _factory.Create(Numbers, "int?[1000]", "Numbers below 10,000, a quarter is null", CreateArrays(() => _random.Next(4) == 0 ? (int?)null : _random.Next(10_000))),
            _factory.Create(Numbers, "double?[1000]", "Random numbers, a quarter is null", CreateArrays(() => _random.Next(4) == 0 ? (double?)null : _random.NextDouble())),
            _factory.Create(Numbers, "Dictionary<int, int>", "1000 entries", CreateValues(() => Enumerable.Range(0, N).ToDictionary(i => i, _ => _random.Next()))),

            _factory.Create(Text, "string[1000], short", "ASCII, 1 to 3 words", CreateArrays(() => CreateText(_random.Next(1, 4)))),
            _factory.Create(Text, "string[1000], accents", "Not only ASCII, about 15 characters", CreateArrays(() => CreateText(2).Replace('e', 'é'))),
            _factory.Create(Text, "string, 10,000 characters", "ASCII", CreateValues(() => CreateLongText(10_000))),
            _factory.Create(Text, "Dictionary<string, int>", "1000 entries", CreateValues(() => Enumerable.Range(0, N).ToDictionary(i => $"{CreateText(1)}-{i}", _ => _random.Next()))),

            _factory.Create(OtherValues, "DateTime[1000]", "Any time in 10 years", dateTimeArrays),
            _factory.Create(OtherValues, "Guid[1000]", "MessagePack writes these as text", guidArrays),
            _factory.Create(OtherValues, "decimal[1000]", "Prices. MessagePack writes these as text", decimalArrays),
            _factory.Create(OtherValues, "OrderStatus[1000]", "An enum with 5 values", CreateArrays(CreateStatus)),

            _factory.CreateForStream(Streams, "Order, stream", "One order, using a MemoryStream", orders),
            _factory.CreateForStream(Streams, "Order[100], stream", "100 orders, using a MemoryStream", orderArrays),

            _factory.Create(Optimized, "Order (optimized)", "The same order as above", orders, optimized),
            _factory.Create(Optimized, "Order[100] (optimized)", "The same orders as above", orderArrays, optimized),
            _factory.Create(Optimized, "DateTime[1000] (optimized)", "The same times as above", dateTimeArrays, optimized),
            _factory.Create(Optimized, "Guid[1000] (optimized)", "The same Guids as above", guidArrays, optimized),
            _factory.Create(Optimized, "decimal[1000] (optimized)", "The same prices as above", decimalArrays, optimized),
        ];
    }

    /// <summary>
    /// Returns the same kind of array for each of the <see cref="ScalingCounts"/>.
    /// </summary>
    public IReadOnlyList<Scenario> CreateAllForScaling() => ScalingCounts
        .Select(count => _factory.Create("Scaling", count.ToString(), "", CreateValues(() => count.CreateValues(CreateOrderLine))))
        .ToArray();

    private T[][] CreateArrays<T>(Func<T> createElement) => CreateValues(() => N.CreateValues(createElement));

    private T[] CreateValues<T>(Func<T> createValue) => ValueCycle.CreateValues(bon, createValue);

    public Order CreateOrder(int lineCount) => new()
    {
        Id = _random.NextInt64(1_000_000_000),
        CreatedAt = CreateDateTime(),
        Status = CreateStatus(),
        Customer = CreateCustomer(),
        Lines = [.. lineCount.CreateValues(CreateOrderLine)],
        Note = _random.Next(2) == 0 ? null : CreateText(6),
        Total = CreatePrice(),
        ShippedAt = _random.Next(2) == 0 ? null : CreateDateTime(),
    };

    private OrderLine CreateOrderLine() => new()
    {
        ProductId = _random.Next(100_000),
        ProductName = CreateText(2),
        Quantity = _random.Next(1, 10),
        UnitPrice = CreatePrice(),
        Weight = _random.NextDouble() * 10,
    };

    private Customer CreateCustomer() => new()
    {
        Id = _random.Next(1_000_000),
        Name = CreateText(2),
        Email = CreateText(1) + "@example.com",
        Address = new() { Street = CreateText(2) + " 12", City = CreateText(1), PostalCode = _random.Next(10_000, 99_999).ToString(), Country = "NL" },
        IsActive = _random.Next(2) == 0,
    };

    private SensorReading CreateSensorReading() => new()
    {
        SensorId = _random.Next(500),
        Timestamp = 1_700_000_000_000 + _random.NextInt64(10_000_000_000),
        Temperature = _random.NextDouble() * 40,
        Humidity = _random.NextSingle(),
        Battery = (short)_random.Next(4200),
        IsValid = _random.Next(10) != 0,
    };

    private Counters CreateCounters() => new()
    {
        Views = _random.Next(10_000),
        Clicks = _random.Next(1000),
        Likes = _random.Next(100),
        Shares = _random.Next(100),
        Replies = _random.Next(100),
    };

    private Profile CreateProfile() => new()
    {
        Age = CreateNullable(() => _random.Next(100)),
        Score = CreateNullable(() => _random.Next(10_000)),
        LastLogin = CreateNullable(() => 1_700_000_000 + _random.NextInt64(10_000_000)),
        AcceptsMail = CreateNullable(() => _random.Next(2) == 0),
        Rating = CreateNullable(() => _random.NextDouble() * 5),
        Bio = _random.Next(2) == 0 ? null : CreateText(5),
    };

    private T? CreateNullable<T>(Func<T> create) where T : struct => _random.Next(2) == 0 ? null : create();

    private Vector CreateVector() => new(_random.NextSingle(), _random.NextSingle(), _random.NextSingle());

    private IMessage CreateMessage() => _random.Next(3) switch
    {
        0 => new TextMessage { SenderId = _random.Next(10_000), Text = CreateText(5) },
        1 => new ImageMessage { SenderId = _random.Next(10_000), Width = _random.Next(4000), Height = _random.Next(4000), Url = $"https://example.com/{_random.Next()}.jpg" },
        _ => new ReactionMessage { SenderId = _random.Next(10_000), MessageId = _random.Next() },
    };

    private TreeNode CreateTree(int depth) => new()
    {
        Value = _random.Next(1000),
        Children = depth == 0 ? [] : [.. 4.CreateValues(() => CreateTree(depth - 1))],
    };

    private OrderStatus CreateStatus() => (OrderStatus)_random.Next(5);

    private DateTime CreateDateTime() => new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(_random.NextInt64(TimeSpan.TicksPerDay * 3650));

    private decimal CreatePrice() => _random.Next(1, 100_000) / 100m;

    private Guid CreateGuid() => new(CreateBytes(16));

    private byte[] CreateBytes(int count)
    {
        var bytes = new byte[count];
        _random.NextBytes(bytes);

        return bytes;
    }

    private string CreateText(int wordCount) => string.Join(' ', wordCount.CreateValues(() => Words[_random.Next(Words.Length)]));

    private string CreateLongText(int length)
    {
        var builder = new StringBuilder();

        while (builder.Length < length)
        {
            builder.Append(CreateText(10)).Append(' ');
        }

        return builder.ToString(0, length);
    }
}
