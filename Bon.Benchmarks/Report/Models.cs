namespace Bon.Benchmarks.Report;

// The types that are used by the report. The MessagePack keys are integers, which is the fastest and most compact way to use MessagePack.

[BonObject, MessagePackObject]
public sealed class Order
{
    [BonMember(1), Key(0)] public long Id { get; set; }
    [BonMember(2), Key(1)] public DateTime CreatedAt { get; set; }
    [BonMember(3), Key(2)] public OrderStatus Status { get; set; }
    [BonMember(4), Key(3)] public required Customer Customer { get; set; }
    [BonMember(5), Key(4)] public List<OrderLine> Lines { get; set; } = [];
    [BonMember(6), Key(5)] public string? Note { get; set; }
    [BonMember(7), Key(6)] public decimal Total { get; set; }
    [BonMember(8), Key(7)] public DateTime? ShippedAt { get; set; }
}

[BonObject]
public enum OrderStatus { New, Paid, Shipped, Delivered, Cancelled }

[BonObject, MessagePackObject]
public sealed class Customer
{
    [BonMember(1), Key(0)] public int Id { get; set; }
    [BonMember(2), Key(1)] public string Name { get; set; } = "";
    [BonMember(3), Key(2)] public string Email { get; set; } = "";
    [BonMember(4), Key(3)] public required Address Address { get; set; }
    [BonMember(5), Key(4)] public bool IsActive { get; set; }
}

[BonObject, MessagePackObject]
public sealed class Address
{
    [BonMember(1), Key(0)] public string Street { get; set; } = "";
    [BonMember(2), Key(1)] public string City { get; set; } = "";
    [BonMember(3), Key(2)] public string PostalCode { get; set; } = "";
    [BonMember(4), Key(3)] public string Country { get; set; } = "";
}

[BonObject, MessagePackObject]
public sealed class OrderLine
{
    [BonMember(1), Key(0)] public int ProductId { get; set; }
    [BonMember(2), Key(1)] public string ProductName { get; set; } = "";
    [BonMember(3), Key(2)] public int Quantity { get; set; }
    [BonMember(4), Key(3)] public decimal UnitPrice { get; set; }
    [BonMember(5), Key(4)] public double Weight { get; set; }
}

[BonObject, MessagePackObject]
public sealed class SensorReading
{
    [BonMember(1), Key(0)] public int SensorId { get; set; }
    [BonMember(2), Key(1)] public long Timestamp { get; set; }
    [BonMember(3), Key(2)] public double Temperature { get; set; }
    [BonMember(4), Key(3)] public float Humidity { get; set; }
    [BonMember(5), Key(4)] public short Battery { get; set; }
    [BonMember(6), Key(5)] public bool IsValid { get; set; }
}

[BonObject, MessagePackObject]
public sealed class Counters
{
    [BonMember(1), Key(0)] public int Views { get; set; }
    [BonMember(2), Key(1)] public int Clicks { get; set; }
    [BonMember(3), Key(2)] public int Likes { get; set; }
    [BonMember(4), Key(3)] public int Shares { get; set; }
    [BonMember(5), Key(4)] public int Replies { get; set; }
}

[BonObject, MessagePackObject]
public sealed class Profile
{
    [BonMember(1), Key(0)] public int? Age { get; set; }
    [BonMember(2), Key(1)] public int? Score { get; set; }
    [BonMember(3), Key(2)] public long? LastLogin { get; set; }
    [BonMember(4), Key(3)] public bool? AcceptsMail { get; set; }
    [BonMember(5), Key(4)] public double? Rating { get; set; }
    [BonMember(6), Key(5)] public string? Bio { get; set; }
}

[BonObject, MessagePackObject]
public readonly record struct Vector([property: BonMember(1), Key(0)] float X, [property: BonMember(2), Key(1)] float Y, [property: BonMember(3), Key(2)] float Z);

[BonObject, MessagePackObject]
public sealed class TreeNode
{
    [BonMember(1), Key(0)] public int Value { get; set; }
    [BonMember(2), Key(1)] public List<TreeNode> Children { get; set; } = [];
}

[BonObject, MessagePackObject]
[BonDerivedType(1, typeof(TextMessage)), UnionTag(typeof(TextMessage), 1)]
[BonDerivedType(2, typeof(ImageMessage)), UnionTag(typeof(ImageMessage), 2)]
[BonDerivedType(3, typeof(ReactionMessage)), UnionTag(typeof(ReactionMessage), 3)]
public interface IMessage;

[BonObject, MessagePackObject]
public sealed class TextMessage : IMessage
{
    [BonMember(1), Key(0)] public int SenderId { get; set; }
    [BonMember(2), Key(1)] public string Text { get; set; } = "";
}

[BonObject, MessagePackObject]
public sealed class ImageMessage : IMessage
{
    [BonMember(1), Key(0)] public int SenderId { get; set; }
    [BonMember(2), Key(1)] public int Width { get; set; }
    [BonMember(3), Key(2)] public int Height { get; set; }
    [BonMember(4), Key(3)] public string Url { get; set; } = "";
}

[BonObject, MessagePackObject]
public sealed class ReactionMessage : IMessage
{
    [BonMember(1), Key(0)] public int SenderId { get; set; }
    [BonMember(2), Key(1)] public int MessageId { get; set; }
}

/// <summary>
/// An <see cref="OrderLine"/> as another version of an application could define it: a member less and a member more.
/// </summary>
[BonObject, MessagePackObject]
public sealed class OrderLineV2
{
    [BonMember(1), Key(0)] public int ProductId { get; set; }
    [BonMember(3), Key(2)] public int Quantity { get; set; }
    [BonMember(4), Key(3)] public decimal UnitPrice { get; set; }
    [BonMember(5), Key(4)] public double Weight { get; set; }
    [BonMember(6), Key(5)] public double Discount { get; set; }
}
