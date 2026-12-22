namespace Bon.Serializer.Test.BonObjects;

/// <summary>
/// The type parameter is unconstrained, so if T is a value type then the type of the member is T and not Nullable&lt;T&gt;.
/// </summary>
[BonObject]
public sealed record class WithAnnotatedMember<T>([property: BonMember(1)] T? Value);

[BonObject]
public sealed record class WithNullableStructMember<T>([property: BonMember(1)] T? Value) where T : struct;

[BonObject]
public sealed record class WithAnnotatedMembers(
    [property: BonMember(1)] WithAnnotatedMember<int> Int,
    [property: BonMember(2)] WithAnnotatedMember<int?> NullableInt,
    [property: BonMember(3)] WithAnnotatedMember<string> String,
    [property: BonMember(4)] WithAnnotatedMember<(int, string)> Tuple,
    [property: BonMember(5)] WithAnnotatedMember<DayOfWeek> Enum,
    [property: BonMember(6)] WithAnnotatedMember<House> Struct,
    [property: BonMember(7)] WithNullableStructMember<int> NullableStruct);
