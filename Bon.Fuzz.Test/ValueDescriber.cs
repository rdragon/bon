using System.Security.Cryptography;

namespace Bon.Fuzz.Test;

/// <summary>
/// Converts a value to a text that contains all data of the value.
/// </summary>
internal static class ValueDescriber
{
    private const int MaxLength = 300;
    private const int HashLength = 16;

    /// <summary>
    /// The text is on one line. The last part of a long text is replaced by a hash.
    /// </summary>
    public static string Describe(Type type, object? value)
    {
        var builder = new StringBuilder();
        Append(builder, type, value);
        var text = builder.ToString();

        return text.Length <= MaxLength ? text : $"{text[..MaxLength]}... {Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..HashLength]}";
    }

    private static void Append(StringBuilder builder, Type type, object? value)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (value is null)
        {
            builder.Append("null");
            return;
        }

        switch (TypeModel.GetKind(type))
        {
            case TypeKind.Object or TypeKind.Union:
                var valueType = value.GetType();
                var members = TypeModel.GetObject(valueType).Members;
                builder.Append(valueType.Name);
                AppendAll(builder, members.Select(member => (member.Type, member.Get(value))));
                break;

            case TypeKind.Collection:
                var elementType = TypeModel.GetElementType(type)!;
                AppendAll(builder, ((IEnumerable)value).Cast<object?>().Select(element => (elementType, element)));
                break;

            case TypeKind.Tuple:
                AppendAll(builder, TypeModel.GetItems(type, value));
                break;

            default:
                AppendScalar(builder, value);
                break;
        }
    }

    private static void AppendAll(StringBuilder builder, IEnumerable<(Type Type, object? Value)> items)
    {
        builder.Append('{');

        foreach (var (type, value) in items)
        {
            Append(builder, type, value);
            builder.Append(' ');
        }

        builder.Append('}');
    }

    private static void AppendScalar(StringBuilder builder, object value) => builder.Append(value switch
    {
        string text => string.Concat(text.Select(c => c is > ' ' and <= '~' and not '\\' ? c.ToString() : $"\\{(int)c:x4}").Prepend("\"").Append("\"")),
        char c => ((int)c).ToString(CultureInfo.InvariantCulture),
        Enum => Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        DateTime or DateTimeOffset or DateOnly or TimeOnly => ((IFormattable)value).ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    });
}
