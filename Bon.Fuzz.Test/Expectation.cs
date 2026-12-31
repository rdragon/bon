using System.Numerics;

namespace Bon.Fuzz.Test;

/// <summary>
/// Checks whether a value was read correctly, also if it was read as another type.
/// This is a separate implementation of the rules in docs/evolving-types.md, that does not use the code of Bon.
/// </summary>
internal static class Expectation
{
    public static void Check(Type sourceType, object? source, Type targetType, object? target, ValuePath? path = null)
    {
        var originalTargetType = targetType;
        sourceType = Nullable.GetUnderlyingType(sourceType) ?? sourceType;
        targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        var kind = TypeModel.GetKind(sourceType);

        if (source is null || kind != TypeModel.GetKind(targetType))
        {
            Require(Equals(target, originalTargetType.IsValueType ? Activator.CreateInstance(originalTargetType) : null), path, source, target);
            return;
        }

        if (kind == TypeKind.Union)
        {
            var id = TypeModel.GetImplementations(sourceType).First(pair => pair.Value == source.GetType()).Key;
            var implementation = TypeModel.GetImplementations(targetType).GetValueOrDefault(id);
            Require(target?.GetType() == implementation, path, source, target);

            if (implementation is not null)
            {
                CheckMembers(source.GetType(), source, implementation, target!, path);
            }

            return;
        }

        if (source is string && target is null && Nullable.GetUnderlyingType(originalTargetType) is not null)
        {
            // Text that cannot be converted becomes null.
            return;
        }

        Require(target is not null, path, source, target);

        switch (kind)
        {
            case TypeKind.Object: CheckMembers(sourceType, source, targetType, target!, path); break;
            case TypeKind.Collection: CheckElements(sourceType, source, targetType, target!, path); break;
            case TypeKind.Tuple: CheckItems(sourceType, source, targetType, target!, path); break;
            default: Require(IsExpectedScalar(source, target!), path, source, target); break;
        }
    }

    private static void CheckMembers(Type sourceType, object source, Type targetType, object target, ValuePath? path)
    {
        var sourceMembers = TypeModel.GetObject(sourceType).Members;
        var targetModel = TypeModel.GetObject(targetType);

        foreach (var member in targetModel.Members)
        {
            var memberPath = new ValuePath(path, member);
            var value = member.Get(target);
            var sourceMember = sourceMembers.FirstOrDefault(sourceMember => sourceMember.Id == member.Id);

            if (sourceMember is not null && GetKind(sourceMember.Type) == GetKind(member.Type))
            {
                Check(sourceMember.Type, sourceMember.Get(source), member.Type, value, memberPath);
            }
            else
            {
                var expected = targetModel.GetDefault(member);
                Require(Equals(value, expected) || (value is ICollection { Count: 0 } && expected is ICollection { Count: 0 }), memberPath, expected, value);
            }
        }
    }

    private static TypeKind GetKind(Type type) => TypeModel.GetKind(Nullable.GetUnderlyingType(type) ?? type);

    private static void CheckElements(Type sourceType, object source, Type targetType, object target, ValuePath? path)
    {
        var sourceElements = ((IEnumerable)source).Cast<object?>().ToArray();
        var targetElements = ((IEnumerable)target).Cast<object?>().ToArray();
        var sourceElementType = TypeModel.GetElementType(sourceType)!;
        var targetElementType = TypeModel.GetElementType(targetType)!;
        // Elements of a set or dictionary are already different, so they can only become the same if their type changes.
        var canMerge = IsSetOrDictionary(targetType) && !(IsSetOrDictionary(sourceType) && sourceElementType == targetElementType);

        if (canMerge && targetElements.Length < sourceElements.Length && targetElements.Length > 0)
        {
            // Different elements became the same element. It is not checked which ones.
            return;
        }

        Require(sourceElements.Length == targetElements.Length, new ValuePath(path, "Count"), sourceElements.Length, targetElements.Length);

        for (var i = 0; i < sourceElements.Length; i++)
        {
            Check(sourceElementType, sourceElements[i], targetElementType, targetElements[i], new ValuePath(path, i));
        }
    }

    private static bool IsSetOrDictionary(Type type) => TypeModel.IsSet(type) || TypeModel.IsDictionary(type);

    private static void CheckItems(Type sourceType, object source, Type targetType, object target, ValuePath? path)
    {
        var sourceItems = TypeModel.GetItems(sourceType, source);
        var targetItems = TypeModel.GetItems(targetType, target);

        for (var i = 0; i < sourceItems.Length; i++)
        {
            Check(sourceItems[i].Type, sourceItems[i].Value, targetItems[i].Type, targetItems[i].Value, new ValuePath(path, $"Item{i + 1}"));
        }
    }

    private static bool IsExpectedScalar(object source, object target)
    {
        source = GetNumberOfEnum(source);
        target = GetNumberOfEnum(target);

        return (source, target) switch
        {
            // Half of a surrogate pair is replaced.
            (string x, string y) => Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(x)) == y,
            // Random text is almost never a number, so it is only checked that this does not throw an exception.
            (string, _) => true,
            (_, string y) => GetInteger(source).ToString(CultureInfo.InvariantCulture) == y,
            (float x, float y) => BitConverter.SingleToInt32Bits(x) == BitConverter.SingleToInt32Bits(y),
            (double x, double y) => BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y),
            (float x, double y) => BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y),
            (double x, float y) => BitConverter.SingleToInt32Bits((float)x) == BitConverter.SingleToInt32Bits(y),
            // This also compares the number of decimal places, but not the sign of zero, which is lost in the JSON.
            (decimal x, decimal y) => x.ToString(CultureInfo.InvariantCulture) == y.ToString(CultureInfo.InvariantCulture),
            (DateTime or DateTimeOffset, DateTime y) => GetTicks(source) == y.Ticks && y.Kind == DateTimeKind.Utc,
            (DateTime or DateTimeOffset, DateTimeOffset y) => GetTicks(source) == y.Ticks && y.Offset == TimeSpan.Zero,
            (bool or char or Guid or DateOnly or TimeOnly or TimeSpan, _) => source.Equals(target),
            _ => BigInteger.Clamp(GetInteger(source), GetLimits(target).Min, GetLimits(target).Max) == GetInteger(target),
        };
    }

    private static object GetNumberOfEnum(object value) =>
        value is Enum ? Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()), CultureInfo.InvariantCulture) : value;

    private static BigInteger GetInteger(object value) =>
        value is ulong number ? number : Convert.ToInt64(value, CultureInfo.InvariantCulture);

    private static (BigInteger Min, BigInteger Max) GetLimits(object value) => value switch
    {
        byte => (byte.MinValue, byte.MaxValue),
        sbyte => (sbyte.MinValue, sbyte.MaxValue),
        short => (short.MinValue, short.MaxValue),
        ushort => (ushort.MinValue, ushort.MaxValue),
        int => (int.MinValue, int.MaxValue),
        uint => (uint.MinValue, uint.MaxValue),
        long => (long.MinValue, long.MaxValue),
        ulong => (ulong.MinValue, ulong.MaxValue),
        _ => throw new ArgumentException($"{value.GetType()} is not an integer."),
    };

    private static long GetTicks(object value) => value is DateTime dateTime ? dateTime.Ticks : ((DateTimeOffset)value).UtcTicks;

    private static void Require(bool condition, ValuePath? path, object? source, object? target)
    {
        if (!condition)
        {
            throw new UnexpectedValueException($"value{path} was {Describe(source)} but is read as {Describe(target)}.");
        }
    }

    private static string Describe(object? value)
    {
        var text = value switch
        {
            null => "null",
            string => $"\"{value}\"",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => TypeModel.GetName(value.GetType()),
        };

        return text.Length > 100 ? $"{text[..100]}... ({text.Length} characters)" : text;
    }
}

internal sealed class UnexpectedValueException(string message) : Exception(message);

/// <summary>
/// The location of a member, item or element inside a value. The text is only created if there is a failure, because creating it is slow.
/// </summary>
/// <param name="Part">A member, the name of an item, or the index of an element.</param>
internal sealed record ValuePath(ValuePath? Parent, object Part)
{
    public override string ToString() => Parent + (Part is int index ? $"[{index}]" : $".{(Part as MemberModel)?.Name ?? Part}");
}
