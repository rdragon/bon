using System.Globalization;

namespace Bon.Serializer.Deserialization;

/// <summary>
/// Prints the value in the body of a message. The names are the same as those of <see cref="FullSchemaPrinter"/>.
/// </summary>
internal sealed class BodyPrinter(BonReader reader, StringBuilder output)
{
    /// <summary>
    /// Deeper levels get the same indentation as this level. Otherwise the output could be gigabytes for a small message with thousands of
    /// levels.
    /// </summary>
    private const int MaxIndentationLevel = 10;

    private int _level;

    public void Print(Schema schema)
    {
        switch (schema)
        {
            case { IsNative: true }: output.Append(ReadNative(schema.SchemaType) ?? "null"); break;
            case { IsUnion: true }: PrintUnion(schema); break;
            case { IsArray: true }: PrintArray(schema); break;
            case { IsTuple: true }: PrintTuple(schema); break;
            default: PrintRecord(schema); break;
        }
    }

    private string? ReadNative(SchemaType schemaType)
    {
        // Bookmark 659516266 (native serialization)
        return schemaType switch
        {
            SchemaType.String => NativeSerializer.ReadString(reader) is { } text ? Quote(text, '"') : null,
            SchemaType.Byte => ToText(NativeSerializer.ReadByte(reader)),
            SchemaType.SByte => ToText(NativeSerializer.ReadSByte(reader)),
            SchemaType.Short => ToText(NativeSerializer.ReadShort(reader)),
            SchemaType.UShort => ToText(NativeSerializer.ReadUShort(reader)),
            SchemaType.Int => ToText(NativeSerializer.ReadInt(reader)),
            SchemaType.UInt => ToText(NativeSerializer.ReadUInt(reader)),
            SchemaType.Long => ToText(NativeSerializer.ReadLong(reader)),
            SchemaType.ULong => ToText(NativeSerializer.ReadULong(reader)),
            SchemaType.Float => ToText(NativeSerializer.ReadFloat(reader)),
            SchemaType.Double => ToText(NativeSerializer.ReadDouble(reader)),
            SchemaType.NullableDecimal => ToText(NativeSerializer.ReadNullableDecimal(reader)),
            SchemaType.WholeNumber => ToText(WholeNumberSerializer.Read(reader)),
            SchemaType.SignedWholeNumber => ToText(WholeNumberSerializer.ReadSigned(reader)),
            SchemaType.FractionalNumber => FractionalNumberSerializer.ReadAsString(reader),
            SchemaType.Char => NativeSerializer.ReadNullableChar(reader) is { } character ? Quote([character], '\'') : null,
            SchemaType.Date => NativeSerializer.ReadNullableDateOnly(reader)?.ToString("O", CultureInfo.InvariantCulture),
            SchemaType.Guid => NativeSerializer.ReadNullableGuid(reader)?.ToString(),
        };
    }

    private static string? ToText(IFormattable? value) => value?.ToString(null, CultureInfo.InvariantCulture);

    private static string? ToText(decimal? value)
    {
        var text = ToText((IFormattable?)value);

        // .NET does not write the minus sign of a decimal zero.
        return value is 0 && decimal.IsNegative(value.Value) ? "-" + text : text;
    }

    /// <summary>
    /// Returns the text as a C# literal, so that it always fits on one line.
    /// </summary>
    private static string Quote(ReadOnlySpan<char> text, char quote)
    {
        var result = new StringBuilder(text.Length + 2).Append(quote);

        foreach (var character in text)
        {
            _ = character switch
            {
                '\n' => result.Append(@"\n"),
                '\r' => result.Append(@"\r"),
                '\t' => result.Append(@"\t"),
                '\\' => result.Append(@"\\"),
                _ when character == quote => result.Append('\\').Append(quote),
                // These are line breaks, but not control characters.
                '\u2028' or '\u2029' => result.Append($"\\u{(int)character:X4}"),
                // A char can be half of a surrogate pair. In a string both halves are always present.
                _ when char.IsControl(character) || quote == '\'' && char.IsSurrogate(character) => result.Append($"\\u{(int)character:X4}"),
                _ => result.Append(character),
            };
        }

        return result.Append(quote).ToString();
    }

    private void PrintRecord(Schema schema)
    {
        // See bookmark 831853187 for all places where a record is serialized/deserialized.

        BonReader.EnsureSufficientStack();

        if (IsNull(schema))
        {
            return;
        }

        var members = schema.Members;
        var multiLine = members.Any(member => !member.Schema.IsNative);
        output.Append(LimitedSchemaPrinter.GetNameOfCustomSchema(schema)).Append(' ');
        Open('{');

        for (var i = 0; i < members.Count; i++)
        {
            StartItem(i, multiLine, " ");
            output.Append("Member_").Append(members[i].Id).Append(" = ");
            Print(members[i].Schema);
        }

        Close('}', multiLine, " ");
    }

    private void PrintTuple(Schema schema)
    {
        // See bookmark 747115664 for all places where a tuple is serialized/deserialized.

        if (IsNull(schema))
        {
            return;
        }

        var items = schema.SchemaArguments;
        var multiLine = items.Any(item => !item.IsNative);
        Open('(');

        for (var i = 0; i < items.Count; i++)
        {
            StartItem(i, multiLine);
            Print(items[i]);
        }

        Close(')', multiLine);
    }

    private void PrintUnion(Schema schema)
    {
        // See bookmark 628227999 for all places where a union is serialized/deserialized.

        if (IntSerializer.Read(reader) is not int id)
        {
            output.Append("null");
            return;
        }

        var recordSchema = schema.FindMemberSchema(id) ??
            throw new DeserializationFailedException($"Unknown union ID {id}.");

        output.Append(id).Append(": ");
        PrintRecord(recordSchema);
    }

    private void PrintArray(Schema schema)
    {
        // See bookmark 791351735 for all places where an array is serialized/deserialized.

        if (IntSerializer.ReadCount(reader) is not int count)
        {
            output.Append("null");
            return;
        }

        var element = schema.SchemaArguments[0];
        var multiLine = count > 0 && !element.IsNative;
        Open('[');

        for (var i = 0; i < count; i++)
        {
            StartItem(i, multiLine);
            Print(element);
        }

        Close(']', multiLine);
    }

    /// <summary>
    /// Prints null and returns true if the record or tuple is null.
    /// </summary>
    private bool IsNull(Schema schema)
    {
        if (!schema.IsNullable || reader.ReadByte() != NativeSerializer.NULL)
        {
            return false;
        }

        output.Append("null");
        return true;
    }

    private void Open(char bracket)
    {
        output.Append(bracket);
        _level++;
    }

    /// <param name="multiLine">
    /// Whether every item gets its own line. This is the case if the items can contain other items.
    /// </param>
    /// <param name="padding">The text between the brackets and the items if everything is on one line.</param>
    private void StartItem(int index, bool multiLine, string padding = "")
    {
        if (index > 0)
        {
            output.Append(multiLine ? "," : ", ");
        }

        if (multiLine)
        {
            StartLine();
        }
        else if (index == 0)
        {
            output.Append(padding);
        }
    }

    private void Close(char bracket, bool multiLine, string padding = "")
    {
        _level--;

        if (multiLine)
        {
            StartLine();
        }
        else
        {
            output.Append(padding);
        }

        output.Append(bracket);
    }

    private void StartLine() => output.AppendLine().Append(' ', 4 * Math.Min(_level, MaxIndentationLevel));
}
