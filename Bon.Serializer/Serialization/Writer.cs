namespace Bon.Serializer.Serialization;

/// <param name="Write">A delegate of the form <c>Action&lt;BinaryWriter, T&gt;</c>.</param>
/// <param name="TopLevelNumberType">
/// If different from <see cref="TopLevelNumberType.None"/> then <see cref="TopLevelNumberWriter"/> instead of <see cref="WriterStore"/> can
/// be used to write the message.
/// </param>
internal readonly record struct Writer(Delegate Write, TopLevelNumberType TopLevelNumberType = TopLevelNumberType.None)
{
    public Writer<T> Convert<T>() => new((Action<BinaryWriter, T>)Write, TopLevelNumberType);
}

/// <param name="Write">Writes a value of type <typeparamref name="T"/> to the stream.</param>
/// <param name="TopLevelNumberType">
/// If different from <see cref="TopLevelNumberType.None"/> then <see cref="TopLevelNumberWriter"/> instead of <see cref="WriterStore"/> can
/// be used to write the message.
/// </param>
internal readonly record struct Writer<T>(Action<BinaryWriter, T> Write, TopLevelNumberType TopLevelNumberType);
