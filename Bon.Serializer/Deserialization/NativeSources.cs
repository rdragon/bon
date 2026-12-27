using System.Globalization;

namespace Bon.Serializer.Deserialization;

/// <summary>
/// Reads a native value (a number, a string or a char) that was written with a certain schema type, and converts it to the requested type.
/// The methods are static abstract, so that the JIT compiler can inline the reading and converting into a single method.
/// </summary>
internal interface INativeSource
{
    /// <summary>
    /// A number results in the text of the number. A char results in a string with only that char.
    /// </summary>
    static abstract string? ReadString(BinaryReader reader);

    /// <summary>
    /// The number 0 is false and everything else is true, including NaN.
    /// A string is "true" or "false" (in any casing), or else it is parsed as a number.
    /// A char is treated as its character code.
    /// </summary>
    static abstract bool? ReadBool(BinaryReader reader);

    /// <summary>
    /// A number is a character code, and is first converted to the closest number that fits in a char.
    /// A string that does not consist of exactly one char results in null.
    /// </summary>
    static abstract char? ReadChar(BinaryReader reader);

    /// <summary>
    /// A number results in the closest number that fits in the target type. Fractions are truncated if the target is an integer.
    /// NaN results in null if the target type is an integer or decimal, because these types cannot represent it.
    /// A string is parsed as a number, which is then converted like any other number. It results in null if it is not a number.
    /// A char is treated as its character code.
    /// </summary>
    static abstract T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T>;
}

internal readonly struct StringSource : INativeSource
{
    public static string? ReadString(BinaryReader reader) => NativeReader.ReadString(reader);

    public static bool? ReadBool(BinaryReader reader)
    {
        var text = NativeReader.ReadString(reader);

        return
            bool.TryParse(text, out var value) ? value :
            TryParse<double>(text, out var number) ? number != 0 :
            null;
    }

    public static char? ReadChar(BinaryReader reader) => NativeReader.ReadString(reader) is [var value] ? value : null;

    public static T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T> => ParseNumber<T>(NativeReader.ReadString(reader));

    /// <summary>
    /// See <see cref="INativeSource.ReadNumber"/>.
    /// </summary>
    public static T? ParseNumber<T>(string? text) where T : struct, INumber<T>
    {
        if (TryParse<T>(text, out var number))
        {
            return number;
        }

        // The text can still be a number that has a fraction or that does not fit in the target type.
        // A decimal is tried first, because a double cannot represent every long.
        return
            TryParse<decimal>(text, out var decimalNumber) ? NumberConverter.Convert<decimal, T>(decimalNumber) :
            TryParse<double>(text, out var doubleNumber) ? NumberConverter.Convert<double, T>(doubleNumber) :
            null;
    }

    private static bool TryParse<T>(string? text, out T number) where T : struct, INumber<T> =>
        T.TryParse(text, GetStyles<T>(), CultureInfo.InvariantCulture, out number);

    /// <summary>
    /// Every type that can have a fraction accepts the same text, so that the text of a double, such as 1E+20, can be read as a decimal.
    /// Thousands separators are not allowed. Otherwise "1,5", which is 1.5 in many cultures, would be read as 15.
    /// </summary>
    private static NumberStyles GetStyles<T>() =>
        typeof(T) == typeof(float) || typeof(T) == typeof(double) || typeof(T) == typeof(decimal)
            ? NumberStyles.Float
            : NumberStyles.Integer;
}

internal readonly struct NumberSource<TReader, TNumber> : INativeSource
    where TReader : INumberReader<TNumber>
    where TNumber : struct, INumber<TNumber>
{
    public static string? ReadString(BinaryReader reader) => TReader.Read(reader)?.ToString(null, CultureInfo.InvariantCulture);

    public static bool? ReadBool(BinaryReader reader) => TReader.Read(reader) is { } number ? !TNumber.IsZero(number) : null;

    public static char? ReadChar(BinaryReader reader) => (char?)ReadNumber<ushort>(reader);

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

    public static char? ReadChar(BinaryReader reader) => (char?)ReadNumber<ushort>(reader);

    public static T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T> =>
        FractionalNumberSerializer.Read(reader) is { } number ? NumberConverter.Convert<double, T>(number) : null;
}

internal readonly struct CharSource : INativeSource
{
    public static string? ReadString(BinaryReader reader) => ReadChar(reader)?.ToString();

    public static bool? ReadBool(BinaryReader reader) => ReadChar(reader) is { } value ? value != 0 : null;

    public static char? ReadChar(BinaryReader reader) => NativeSerializer.ReadNullableChar(reader);

    public static T? ReadNumber<T>(BinaryReader reader) where T : struct, INumber<T> =>
        ReadChar(reader) is { } value ? NumberConverter.Convert<ushort, T>(value) : null;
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
