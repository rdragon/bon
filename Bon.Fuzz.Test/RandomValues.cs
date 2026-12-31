using System.Collections.ObjectModel;

namespace Bon.Fuzz.Test;

/// <summary>
/// Creates random values, with a preference for values and sizes where the format or the code changes.
/// </summary>
internal sealed class RandomValues(Random random)
{
    private const int MaxDepth = 7;

    /// <summary>
    /// The number of values that can still be created before the collections become empty and the members become null.
    /// Without a limit a few huge values would take up most of the time.
    /// </summary>
    private int _remainingCount = 2000;

    /// <summary>
    /// Lengths around the sizes that the conversion of short strings, the length prefix of a string and the buffers handle in a different way.
    /// </summary>
    private static readonly int[] StringLengths =
        [0, 1, 2, 7, 8, 9, 15, 16, 17, 41, 42, 43, 44, 63, 64, 65, 126, 127, 128, 129, 200, 255, 256, 257];

    /// <param name="isKey">Whether the value is an element of a set or the key of a dictionary.</param>
    public object? Create(Type type, int depth = 0, bool isKey = false)
    {
        _remainingCount--;

        if (Nullable.GetUnderlyingType(type) is { } underlyingType)
        {
            return random.Next(4) == 0 ? null : Create(underlyingType, depth, isKey);
        }

        if (!type.IsValueType && !isKey && random.Next(depth == 0 ? 25 : 9) == 0)
        {
            return null;
        }

        switch (TypeModel.GetKind(type))
        {
            case TypeKind.Object:
                return CreateObject(type, depth);

            case TypeKind.Union:
                var implementations = TypeModel.GetImplementations(type);
                return CreateObject(implementations.Values.ElementAt(random.Next(implementations.Count)), depth + 1);

            case TypeKind.Collection:
                return CreateCollection(type, TypeModel.GetElementType(type)!, depth);

            case TypeKind.Tuple:
                return Activator.CreateInstance(type, [.. type.GetGenericArguments().Select(item => Create(item, depth + 1, isKey))]);

            default:
                return CreateScalar(type, isKey);
        }
    }

    private object CreateObject(Type type, int depth)
    {
        var model = TypeModel.GetObject(type);

        return model.Create([.. model.Members.Select(member =>
            IsTooLarge(depth) && !member.Type.IsValueType ? null : Create(member.Type, depth + 1))]);
    }

    private bool IsTooLarge(int depth) => depth > MaxDepth || _remainingCount <= 0;

    private object CreateCollection(Type type, Type elementType, int depth)
    {
        var count =
            IsTooLarge(depth) ? 0 :
            // Large enough to need more than one buffer.
            (elementType.IsPrimitive || elementType.IsEnum) && random.Next(12) == 0 ? random.Next(100, 3000) :
            depth == 0 && random.Next(3) == 0 ? random.Next(60) :
            random.Next(5);

        if (TypeModel.IsDictionary(type))
        {
            var dictionary = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type.GetGenericArguments()))!;
            var (keyType, valueType) = (type.GetGenericArguments()[0], type.GetGenericArguments()[1]);

            for (var i = 0; i < count; i++)
            {
                dictionary[Create(keyType, depth + 1, isKey: true)!] = Create(valueType, depth + 1);
            }

            return dictionary;
        }

        var isSet = TypeModel.IsSet(type);
        var array = Array.CreateInstance(elementType, count);

        for (var i = 0; i < count; i++)
        {
            array.SetValue(Create(elementType, depth + 1, isSet), i);
        }

        // An interface can be implemented by a class that Bon does not know.
        var candidates =
            type.IsArray ? [] :
            isSet ? [typeof(HashSet<>)] :
            type.IsClass ? [typeof(List<>)] :
            new[] { typeof(List<>), typeof(Collection<>), typeof(LinkedList<>), typeof(Queue<>), typeof(LazySequence<>) }
                .Where(candidate => type.IsAssignableFrom(candidate.MakeGenericType(elementType)))
                .ToArray();
        var index = random.Next(candidates.Length + (type.IsInterface && !isSet ? 1 : 0));

        if (index == candidates.Length)
        {
            return array;
        }

        var result = candidates[index].MakeGenericType(elementType);

        return Activator.CreateInstance(result, candidates[index] == typeof(Collection<>) ?
            Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType), array) :
            array)!;
    }

    /// <summary>
    /// A sequence without a known count.
    /// </summary>
    private sealed class LazySequence<T>(T[] items) : IEnumerable<T>
    {
        public IEnumerator<T> GetEnumerator() => items.Where(_ => true).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private object CreateScalar(Type type, bool isKey) =>
        type.IsEnum ? Enum.ToObject(type, random.Next(3) == 0 ? (byte)random.Next(2) : CreateInteger(Enum.GetUnderlyingType(type))) :
        type == typeof(string) ? CreateString(isKey) :
        type == typeof(bool) ? random.Next(2) == 0 :
        type == typeof(char) ? (char)random.Next(random.Next(2) == 0 ? 128 : 65536) :
        type == typeof(float) ? CreateFloat() :
        type == typeof(double) ? CreateDouble() :
        type == typeof(decimal) ? CreateDecimal() :
        type == typeof(Guid) ? CreateGuid() :
        type == typeof(DateTime) ? new DateTime(CreateTicks(), random.Next(2) == 0 ? DateTimeKind.Utc : DateTimeKind.Unspecified) :
        type == typeof(DateTimeOffset) ? CreateDateTimeOffset() :
        type == typeof(DateOnly) ? DateOnly.FromDayNumber(random.Next(random.Next(3) == 0 ? 200 : DateOnly.MaxValue.DayNumber + 1)) :
        type == typeof(TimeOnly) ? new TimeOnly(random.NextInt64(TimeOnly.MaxValue.Ticks + 1)) :
        type == typeof(TimeSpan) ? new TimeSpan((long)CreateBits()) :
        CreateInteger(type);

    private object CreateInteger(Type type)
    {
        var bits = CreateBits();

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Byte => (byte)bits,
            TypeCode.SByte => (sbyte)bits,
            TypeCode.Int16 => (short)bits,
            TypeCode.UInt16 => (ushort)bits,
            TypeCode.Int32 => (int)bits,
            TypeCode.UInt32 => (uint)bits,
            TypeCode.Int64 => (long)bits,
            TypeCode.UInt64 => bits,
            _ => throw new ArgumentException($"No random value for {type}."),
        };
    }

    /// <summary>
    /// Returns a number of any size, or a number next to a power of two.
    /// </summary>
    private ulong CreateBits()
    {
        var bits = (ulong)random.NextInt64(long.MinValue, long.MaxValue);

        return random.Next(5) switch
        {
            0 => 0,
            1 => bits,
            2 => (1UL << random.Next(64)) + 1 - (ulong)random.Next(3),
            3 => ~(bits >> random.Next(64)),
            _ => bits >> random.Next(64),
        };
    }

    private long CreateTicks() => random.Next(6) switch
    {
        0 => 0,
        1 => DateTime.MaxValue.Ticks,
        2 => random.Next(100_000),
        _ => random.NextInt64(DateTime.MaxValue.Ticks + 1),
    };

    private DateTimeOffset CreateDateTimeOffset()
    {
        var value = new DateTimeOffset(CreateTicks(), TimeSpan.Zero);

        return value.Year is > 1 and < 9999 ? value.ToOffset(TimeSpan.FromMinutes(random.Next(-840, 841))) : value;
    }

    private float CreateFloat() => random.Next(8) switch
    {
        0 => 0f,
        1 => -0f,
        2 => float.NaN,
        3 => float.PositiveInfinity,
        4 => float.Epsilon,
        5 => random.Next(-9, 9),
        _ => BitConverter.Int32BitsToSingle(random.Next(0x7F80_0000)),
    };

    private double CreateDouble() => random.Next(8) switch
    {
        0 => 0d,
        1 => -0d,
        2 => double.NaN,
        3 => double.NegativeInfinity,
        4 => double.MaxValue,
        5 => random.Next(-9, 9) / 4d,
        _ => BitConverter.Int64BitsToDouble(random.NextInt64(0x7FF0_0000_0000_0000)),
    };

    private decimal CreateDecimal() => random.Next(5) switch
    {
        0 => 0m,
        1 => decimal.MinValue,
        2 => 1.00m,
        _ => new decimal(CreatePart(), CreatePart(), CreatePart(), random.Next(2) == 0, (byte)random.Next(29)),
    };

    private int CreatePart() => random.Next(2) == 0 ? 0 : random.Next(int.MinValue, int.MaxValue);

    private Guid CreateGuid()
    {
        var bytes = new byte[16];

        if (random.Next(9) > 0)
        {
            random.NextBytes(bytes);
        }

        return new Guid(bytes);
    }

    private string CreateString(bool isKey)
    {
        var length = random.Next(20) switch
        {
            0 => random.Next(300, 6000),
            1 when !isKey => random.Next(16_380, 16_390),
            < 8 => StringLengths[random.Next(StringLengths.Length)],
            _ => random.Next(12),
        };
        // The largest number of bytes that a character takes up in UTF-8.
        var maxSize = random.Next(1, 5);
        var text = new StringBuilder();

        while (text.Length < length)
        {
            switch (random.Next(3) == 0 ? maxSize : 1)
            {
                case 1: text.Append((char)random.Next(128)); break;
                case 2: text.Append((char)random.Next(128, 0x800)); break;
                case 3: text.Append((char)random.Next(0x800, 0xD800)); break;
                default: text.Append(char.ConvertFromUtf32(random.Next(0x1_0000, 0x11_0000))); break;
            }
        }

        if (!isKey && length > 0 && random.Next(40) == 0)
        {
            // Half of a surrogate pair. Two different keys with such a character can become the same key.
            text[random.Next(text.Length)] = (char)random.Next(0xD800, 0xE000);
        }

        return text.ToString();
    }
}
