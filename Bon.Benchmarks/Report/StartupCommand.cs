using System.Diagnostics;
using System.Globalization;
using Bon.Benchmarks.Comparison;

namespace Bon.Benchmarks.Report;

/// <summary>
/// Measures how long the first message takes in a new process, including the creation of the serializer.
/// </summary>
internal static class StartupCommand
{
    public const string Bon = "bon";
    public const string MessagePack = "messagepack";

    public static async Task Run(string serializer, string layoutFile)
    {
        MeasureCommand.UseHighPriority();

        var line = new OrderLine { ProductId = 1, ProductName = "lantern", Quantity = 2, UnitPrice = 9.95m, Weight = 0.5 };
        var address = new Address { Street = "Harbor 12", City = "Delta", PostalCode = "12345", Country = "NL" };
        var customer = new Customer { Id = 1, Name = "Violet", Email = "violet@example.com", Address = address };
        var order = new Order { Id = 1, Customer = customer, Lines = [line, line] };

        var start = Stopwatch.GetTimestamp();

        if (serializer == Bon)
        {
            var bon = await BonSerializer.CreateAsync(new BonSerializerContext(), new FileSystemLayoutFile(layoutFile));
            bon.Deserialize<Order>(bon.Serialize(order));
        }
        else
        {
            MessagePackSerializer.Deserialize<Order>(MessagePackSerializer.Serialize(order));
        }

        Console.WriteLine(Stopwatch.GetElapsedTime(start).TotalMilliseconds.ToString(CultureInfo.InvariantCulture));
    }
}
