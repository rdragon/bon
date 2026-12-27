namespace Bon.Serializer.Test.BonSerialization.Conversions;

/// <summary>
/// When the type of a value changes, the converted value may differ, but reading it must consume exactly the bytes that were written.
/// Otherwise everything after it is corrupted. So every type is written, followed by a marker, and read as every other type.
/// </summary>
public sealed class AlignmentTest : BonSerializerTestBase
{
    private const long Marker = 0x1122334455667788;

    private static readonly DateTime Moment = new(2020, 2, 3, 4, 5, 6, DateTimeKind.Utc);
    private static readonly Guid SomeGuid = new("01020304-0506-0708-090a-0b0c0d0e0fff");

    /// <summary>
    /// The values are chosen such that every length of the variable-width encodings occurs.
    /// </summary>
    private static readonly Kind[] AllKinds =
    [
        .. WithRecord<string?, WithNullableString>(x => new(x), null, "", "1", "-1", "300", "abc", new string('x', 300)),
        .. WithRecord<bool, WithBool>(x => new(x), false, true),
        .. WithRecord<bool?, WithNullableBool>(x => new(x), null, false, true),
        .. WithRecord<byte, WithByte>(x => new(x), 0, 1, 2, 128, byte.MaxValue),
        .. WithRecord<byte?, WithNullableByte>(x => new(x), null, 0, 1, 127, 128, byte.MaxValue),
        .. WithRecord<sbyte, WithSByte>(x => new(x), 0, 1, -1, sbyte.MinValue, sbyte.MaxValue),
        .. WithRecord<sbyte?, WithNullableSByte>(x => new(x), null, 0, -1, sbyte.MinValue, sbyte.MaxValue),
        .. WithRecord<short, WithShort>(x => new(x), 0, 1, -1, short.MinValue, short.MaxValue),
        .. WithRecord<short?, WithNullableShort>(x => new(x), null, 0, -1, short.MinValue, short.MaxValue),
        .. WithRecord<ushort, WithUShort>(x => new(x), 0, 1, 256, ushort.MaxValue),
        .. WithRecord<ushort?, WithNullableUShort>(x => new(x), null, 0, 256, 16384, ushort.MaxValue),
        .. WithRecord<int, WithInt>(x => new(x), 0, 1, -1, 256, int.MinValue, int.MaxValue),
        .. WithRecord<int?, WithNullableInt>(x => new(x), null, 0, -1, 1 << 21, int.MinValue, int.MaxValue),
        .. WithRecord<uint, WithUInt>(x => new(x), 0, 1, 256, uint.MaxValue),
        .. WithRecord<uint?, WithNullableUInt>(x => new(x), null, 0, 128, 16384, 1 << 21, uint.MaxValue),
        .. WithRecord<long, WithLong>(x => new(x), 0, 1, -1, 256, long.MinValue, long.MaxValue),
        .. WithRecord<long?, WithNullableLong>(x => new(x), null, 0, -1, 1L << 36, long.MinValue, long.MaxValue),
        .. WithRecord<ulong, WithULong>(x => new(x), 0, 1, 256, ulong.MaxValue),
        .. WithRecord<ulong?, WithNullableULong>(x => new(x), null, 0, 128, 16384, 1 << 21, 1UL << 36, ulong.MaxValue),
        .. WithRecord<float, WithFloat>(x => new(x), 0, -0f, 1.5f, float.NaN, float.MaxValue),
        .. WithRecord<float?, WithNullableFloat>(x => new(x), null, 0, -0f, 1.5f, float.NaN),
        .. WithRecord<double, WithDouble>(x => new(x), 0, -0d, 1.5, double.NaN, double.MaxValue),
        .. WithRecord<double?, WithNullableDouble>(x => new(x), null, 0, -0d, 1.5, double.NaN),
        .. WithRecord<decimal, WithDecimal>(x => new(x), 0, 1, -1.5m, decimal.MaxValue),
        .. WithRecord<decimal?, WithNullableDecimal>(x => new(x), null, 0, 1, decimal.MinValue),
        .. WithRecord<Guid, WithGuid>(x => new(x), Guid.Empty, SomeGuid),
        .. WithRecord<Guid?, WithNullableGuid>(x => new(x), null, SomeGuid),
        .. WithRecord<char, WithChar>(x => new(x), '\0', 'a', '\u0080', '\u4000', char.MaxValue),
        .. WithRecord<char?, WithNullableChar>(x => new(x), null, 'a', '\u0080', '\u4000', char.MaxValue),
        .. WithRecord<DateTime, WithDateTime>(x => new(x), DateTime.MinValue, Moment, DateTime.MaxValue),
        .. WithRecord<DateTime?, WithNullableDateTime>(x => new(x), null, Moment, DateTime.MaxValue),
        .. WithRecord<DateTimeOffset, WithDateTimeOffset>(x => new(x), DateTimeOffset.MinValue, Moment, DateTimeOffset.MaxValue),
        .. WithRecord<DateTimeOffset?, WithNullableDateTimeOffset>(x => new(x), null, Moment),
        .. WithRecord<TimeSpan, WithTimeSpan>(x => new(x), TimeSpan.Zero, TimeSpan.MinValue, TimeSpan.MaxValue),
        .. WithRecord<TimeSpan?, WithNullableTimeSpan>(x => new(x), null, TimeSpan.MaxValue),
        .. WithRecord<DateOnly, WithDateOnly>(x => new(x), DateOnly.MinValue, new(1, 6, 1), new(2020, 2, 3), DateOnly.MaxValue),
        .. WithRecord<DateOnly?, WithNullableDateOnly>(x => new(x), null, new DateOnly(2020, 2, 3), DateOnly.MaxValue),
        .. WithRecord<TimeOnly, WithTimeOnly>(x => new(x), TimeOnly.MinValue, TimeOnly.MaxValue),
        .. WithRecord<TimeOnly?, WithNullableTimeOnly>(x => new(x), null, TimeOnly.MaxValue),
        new Kind<IntEnum>(IntEnum.A, (IntEnum)(-1)),
        new Kind<IntEnum?>(null, IntEnum.A, (IntEnum)(-1)),
        new Kind<ByteEnum>(ByteEnum.A, ByteEnum.B),
        new Kind<ByteEnum?>(null, ByteEnum.A),

        new Kind<byte[]?>(null, [], [1, 2, 3]),
        new Kind<int[]?>(null, [], [1, -1, int.MaxValue]),
        new Kind<uint?[]?>(null, [null, 1, uint.MaxValue]),
        new Kind<List<string?>?>(null, [null, "abc"]),
        new Kind<int[][]?>(null, [[], [1, 2]]),
        new Kind<(int, string?)>((300, "abc"), (0, null)),
        new Kind<(uint?, bool?)?>(null, (uint.MaxValue, true), (null, null)),
        new Kind<(string?, int, long?)>(("abc", 300, null)),
        // A dictionary with string keys is not included, because reading a null string as a key throws an exception.
        new Kind<Dictionary<int, string?>?>(null, [], new() { [1] = "abc", [300] = null }),

        new Kind<EmptyClass?>(null, new EmptyClass()),
        new Kind<EmptyStruct>(default(EmptyStruct)),
        new Kind<EmptyStruct?>(null, default(EmptyStruct)),
        new Kind<Dog?>(null, new Dog(300)),
        new Kind<Cat?>(null, new Cat("abc")),
        new Kind<IAnimal?>(null, new Dog(300), new Cat("abc")),
        new Kind<Turtle?>(null, new Turtle(1, new Turtle(300, null))),
        new Kind<Tortoise?>(null, new Tortoise("1", new Tortoise("abc", null))),
        new Kind<WithIntOnPositionTwo?>(null, new WithIntOnPositionTwo(300)),
    ];

    private static readonly Dictionary<Type, Kind> Kinds = AllKinds.ToDictionary(kind => kind.Type);

    /// <summary>
    /// The type itself and a record with one member of that type. The records are needed because records with members of
    /// different types can share a layout. The message is then read by the generated code of the target record, which does
    /// not happen for a value that is not a member.
    /// </summary>
    private static Kind[] WithRecord<T, TRecord>(Func<T, TRecord> createRecord, params T[] values) =>
        [new Kind<T>(values), new Kind<TRecord>([.. values.Select(createRecord)])];

    public static TheoryData<Type> SourceTypes => [.. Kinds.Keys];

    [Theory]
    [MemberData(nameof(SourceTypes))]
    public void ReadingAsAnotherTypeConsumesTheWholeValue(Type sourceType)
    {
        var failures = new List<string>();

        foreach (var (message, value) in Kinds[sourceType].Serialize(BonSerializer))
        {
            foreach (var target in Kinds.Values)
            {
                try
                {
                    if (target.ReadMarker(BonSerializer, message) != Marker)
                    {
                        failures.Add($"{value} read as {target.Type}: the marker is corrupted.");
                    }
                }
                catch (Exception exception)
                {
                    failures.Add($"{value} read as {target.Type}: {exception.Message}");
                }
            }
        }

        Assert.Empty(failures);
    }

    private abstract class Kind
    {
        public abstract Type Type { get; }

        public abstract IEnumerable<(byte[] Message, string Value)> Serialize(BonSerializer bonSerializer);

        public abstract long ReadMarker(BonSerializer bonSerializer, byte[] message);
    }

    private sealed class Kind<T>(params T[] values) : Kind
    {
        public override Type Type => typeof(T);

        public override IEnumerable<(byte[] Message, string Value)> Serialize(BonSerializer bonSerializer) =>
            values.Select((value, index) => (bonSerializer.Serialize((value, Marker)), $"Value {index} of {Type}"));

        public override long ReadMarker(BonSerializer bonSerializer, byte[] message) =>
            bonSerializer.Deserialize<(T, long)>(message).Item2;
    }
}
