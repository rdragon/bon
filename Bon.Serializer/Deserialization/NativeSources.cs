using System.Globalization;

namespace Bon.Serializer.Deserialization;

/// <summary>
/// Reads a native value (a number or a string) that was written with a certain schema type, and converts it to the requested type.
/// The methods are static abstract, so that the JIT compiler can inline the reading and converting into a single method.
/// </summary>
internal interface INativeSource
{
    /// <summary>
    /// A number results in the text of the number.
    /// </summary>
    static abstract string? ReadString(BinaryReader reader);

    /// <summary>
    /// The number 0 is false and everything else is true, including NaN. A string is first parsed as a double.
    /// </summary>
    static abstract bool? ReadBool(BinaryReader reader);

    /// <summary>
    /// A number results in the closest number that fits in the target type. Fractions are truncated if the target is an integer.
    /// NaN results in null if the target type is an integer or decimal, because these types cannot represent it.
    /// A string is parsed as the target type and results in null if that fails.
    /// </summary>
    static abstract T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T>;
}

internal readonly struct StringSource : INativeSource
{
    public static string? ReadString(BinaryReader reader) => NativeReader.ReadString(reader);

    public static bool? ReadBool(BinaryReader reader) => ReadNumber<double>(reader) is { } number ? number != 0 : null;

    public static T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T> =>
        T.TryParse(NativeReader.ReadString(reader), GetStyles<T>(), CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>
    /// These are the default styles of each type, except that an exponent is also allowed for a decimal.
    /// Otherwise the text of a double, such as 1E+20, could not be read as a decimal.
    /// </summary>
    private static NumberStyles GetStyles<T>() =>
        typeof(T) == typeof(float) || typeof(T) == typeof(double) ? NumberStyles.Float | NumberStyles.AllowThousands :
        typeof(T) == typeof(decimal) ? NumberStyles.Number | NumberStyles.AllowExponent :
        NumberStyles.Integer;
}

internal readonly struct NumberSource<TReader, TNumber> : INativeSource
    where TReader : INumberReader<TNumber>
    where TNumber : struct, INumber<TNumber>
{
    public static string? ReadString(BinaryReader reader) => TReader.Read(reader)?.ToString(null, CultureInfo.InvariantCulture);

    public static bool? ReadBool(BinaryReader reader) => TReader.Read(reader) is { } number ? !TNumber.IsZero(number) : null;

    public static T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T> =>
        TReader.Read(reader) is { } number ? NumberConverter.Convert<TNumber, T>(number) : null;
}

/// <summary>
/// The data contains either a float or a double.
/// A float can be read as a double without changing its value, but its text would change: 3.7 would become 3.700000047683716.
/// </summary>
internal readonly struct FractionalNumberSource : INativeSource
{
    public static string? ReadString(BinaryReader reader) => FractionalNumberSerializer.ReadAsString(reader);

    public static bool? ReadBool(BinaryReader reader) => FractionalNumberSerializer.Read(reader) is { } number ? number != 0 : null;

    public static T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T> =>
        FractionalNumberSerializer.Read(reader) is { } number ? NumberConverter.Convert<double, T>(number) : null;
}

internal static class NumberConverter
{
    /// <summary>
    /// Converts a number according to the rules at <see cref="INativeSource.ReadNumber"/>.
    /// The JIT compiler removes the check for NaN if the source type is not a floating point type.
    /// </summary>
    public static TTarget? Convert<TSource, TTarget>(TSource number)
        where TSource : struct, INumber<TSource>
        where TTarget : struct, INumber<TTarget> =>
        TSource.IsNaN(number) && typeof(TTarget) != typeof(float) && typeof(TTarget) != typeof(double)
            ? null
            : TTarget.CreateSaturating(number);
}

internal interface INumberReader<T> where T : struct
{
    static abstract T? Read(BinaryReader reader);
}

internal readonly struct ByteReader : INumberReader<byte> { public static byte? Read(BinaryReader reader) => NativeSerializer.ReadByte(reader); }
internal readonly struct SByteReader : INumberReader<sbyte> { public static sbyte? Read(BinaryReader reader) => NativeSerializer.ReadSByte(reader); }
internal readonly struct ShortReader : INumberReader<short> { public static short? Read(BinaryReader reader) => NativeSerializer.ReadShort(reader); }
internal readonly struct UShortReader : INumberReader<ushort> { public static ushort? Read(BinaryReader reader) => NativeSerializer.ReadUShort(reader); }
internal readonly struct IntReader : INumberReader<int> { public static int? Read(BinaryReader reader) => NativeSerializer.ReadInt(reader); }
internal readonly struct UIntReader : INumberReader<uint> { public static uint? Read(BinaryReader reader) => NativeSerializer.ReadUInt(reader); }
internal readonly struct LongReader : INumberReader<long> { public static long? Read(BinaryReader reader) => NativeSerializer.ReadLong(reader); }
internal readonly struct ULongReader : INumberReader<ulong> { public static ulong? Read(BinaryReader reader) => NativeSerializer.ReadULong(reader); }
internal readonly struct FloatReader : INumberReader<float> { public static float? Read(BinaryReader reader) => NativeSerializer.ReadFloat(reader); }
internal readonly struct DoubleReader : INumberReader<double> { public static double? Read(BinaryReader reader) => NativeSerializer.ReadDouble(reader); }
internal readonly struct DecimalReader : INumberReader<decimal> { public static decimal? Read(BinaryReader reader) => NativeSerializer.ReadNullableDecimal(reader); }
internal readonly struct WholeNumberReader : INumberReader<ulong> { public static ulong? Read(BinaryReader reader) => WholeNumberSerializer.Read(reader); }
internal readonly struct SignedWholeNumberReader : INumberReader<long> { public static long? Read(BinaryReader reader) => WholeNumberSerializer.ReadSigned(reader); }
