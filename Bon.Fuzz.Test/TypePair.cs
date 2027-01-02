using System.Buffers;

namespace Bon.Fuzz.Test;

/// <summary>
/// Two versions of a type.
/// </summary>
public abstract class TypePair
{
    public abstract string Name { get; }

    /// <summary>
    /// Writes a random value of both versions, and checks that it can be read as both versions, in all the ways that Bon supports.
    /// </summary>
    /// <param name="reader">Another serializer for the same types. Is used to read the messages if they are self-contained.</param>
    internal abstract void CheckRandomValues(BonSerializer serializer, BonSerializer? reader, Random random);

    /// <summary>
    /// Returns a message with a random value of the first version, and a description of the value.
    /// </summary>
    internal abstract (byte[] Message, string Description) CreateMessage(BonSerializer serializer, Random random);

    /// <summary>
    /// Reads a message as the first version. Returns the description of the value.
    /// Also checks that the second version can be read from the message.
    /// </summary>
    internal abstract string ReadMessage(BonSerializer serializer, byte[] message);
}

public sealed class TypePair<TOld, TNew> : TypePair
{
    public override string Name => $"{TypeModel.GetName(typeof(TOld))} / {TypeModel.GetName(typeof(TNew))}";

    internal override void CheckRandomValues(BonSerializer serializer, BonSerializer? reader, Random random)
    {
        CheckRandomValue<TOld, TNew>(serializer, reader, random);
        CheckRandomValue<TNew, TOld>(serializer, reader, random);
    }

    private static void CheckRandomValue<T, TOther>(BonSerializer serializer, BonSerializer? reader, Random random)
    {
        var value = (T)new RandomValues(random).Create(typeof(T))!;
        var message = serializer.Serialize(value);

        Check<T, T>(value, serializer.Deserialize<T>(message));
        Check<T, TOther>(value, serializer.Deserialize<TOther>(message));
        Check<T, TOther>(value, serializer.Deserialize<TOther>(new SlowStream(message, random.Next(2) == 0, random)));

        if (reader is not null)
        {
            Check<T, T>(value, reader.Deserialize<T>(message));
            Check<T, TOther>(value, reader.Deserialize<TOther>(message));
        }

        CheckMemory(serializer, value, message, random);
        CheckStreams(serializer, value, message, random);
        CheckTruncatedMessage(serializer, value, message, random);
        CheckCorruptMessages<T, TOther>(serializer, reader, value, message, random);

        if (message.Length < 3000 && random.Next(4) == 0)
        {
            CheckDescription(serializer, message);
        }
    }

    private static void Check<TSource, TTarget>(TSource source, TTarget? target) =>
        Expectation.Check(typeof(TSource), source, typeof(TTarget), target);

    private static void CheckMemory<T>(BonSerializer serializer, T value, byte[] message, Random random)
    {
        var writer = new ArrayBufferWriter<byte>();
        serializer.Serialize(writer, value);
        RequireEqual(message, writer.WrittenSpan);

        var bytes = new byte[message.Length + 20];
        random.NextBytes(bytes);
        message.CopyTo(bytes, 7);
        Check<T, T>(value, serializer.Deserialize<T>(bytes.AsMemory(7, message.Length)));
    }

    /// <summary>
    /// Writes two messages after each other to a stream, and reads them from different kinds of streams.
    /// </summary>
    private static void CheckStreams<T>(BonSerializer serializer, T value, byte[] message, Random random)
    {
        var stream = new MemoryStream();
        serializer.Serialize(stream, value);
        serializer.Serialize(stream, value);
        var bytes = stream.ToArray();
        RequireEqual([.. message, .. message], bytes);
        stream.Position = 0;

        foreach (var input in (Stream[])[stream, new MemoryStream(bytes), new SlowStream(bytes, true, random), new SlowStream(bytes, false, random)])
        {
            Check<T, T>(value, serializer.Deserialize<T>(input));
            Check<T, T>(value, serializer.Deserialize<T>(input));

            if (input.ReadByte() != -1)
            {
                throw new UnexpectedValueException("The stream has bytes left after reading the messages.");
            }
        }
    }

    /// <summary>
    /// If the first message would not be read to its exact end, then the second one would not be recognized.
    /// </summary>
    private static void CheckDescription(BonSerializer serializer, byte[] message)
    {
        var description = serializer.Describe(message);
        var value = description.Split("\nclass ")[0].TrimEnd();
        var both = serializer.Describe([.. message, .. message]);

        // Line breaks in strings are escaped, so this text is not part of a value.
        if (both.Contains("\nError   ", StringComparison.Ordinal))
        {
            throw new UnexpectedValueException("A valid message cannot be described.");
        }

        if (!both.StartsWith(description, StringComparison.Ordinal) || !both.EndsWith(value + Environment.NewLine, StringComparison.Ordinal))
        {
            throw new UnexpectedValueException("The same message is described in two ways.");
        }
    }

    private static void CheckTruncatedMessage<T>(BonSerializer serializer, T value, byte[] message, Random random)
    {
        if (random.Next(10) > 0)
        {
            return;
        }

        var truncated = message[..random.Next(message.Length)];

        if (CorruptData.TryRead(truncated, () => serializer.Deserialize<T>(truncated)))
        {
            throw new UnexpectedValueException("A truncated message is read without an error.");
        }

        // The next message must not be affected by the failure.
        Check<T, T>(value, serializer.Deserialize<T>(message));
    }

    private static void CheckCorruptMessages<T, TOther>(
        BonSerializer serializer, BonSerializer? reader, T value, byte[] message, Random random)
    {
        if (message.Length >= 3000)
        {
            return;
        }

        for (var i = 0; i < 3; i++)
        {
            var corrupt = CorruptData.Create(message, random);
            CorruptData.TryRead(corrupt, () => serializer.Deserialize<T>(corrupt));
            CorruptData.TryRead(corrupt, () => serializer.Deserialize<TOther>(corrupt));
            // A stream that cannot seek is not used, because Bon then does not know how many bytes are left and can allocate gigabytes.
            CorruptData.TryRead(corrupt, () => serializer.Deserialize<T>(new SlowStream(corrupt, true, random)));
            CorruptData.TryRead(corrupt, () => serializer.Describe(corrupt));

            if (reader is not null)
            {
                CorruptData.TryRead(corrupt, () => reader.Deserialize<T>(corrupt));
            }
        }

        // The next message must not be affected by the failures.
        Check<T, T>(value, serializer.Deserialize<T>(message));

        if (reader is not null)
        {
            Check<T, T>(value, reader.Deserialize<T>(message));
        }
    }

    private static void RequireEqual(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new UnexpectedValueException("The bytes depend on where the message is written to.");
        }
    }

    internal override (byte[] Message, string Description) CreateMessage(BonSerializer serializer, Random random)
    {
        var value = (TOld)new RandomValues(random).Create(typeof(TOld))!;
        var message = serializer.Serialize(value);
        var result = serializer.Deserialize<TOld>(message);
        Check<TOld, TOld>(value, result);

        return (message, ValueDescriber.Describe(typeof(TOld), result));
    }

    internal override string ReadMessage(BonSerializer serializer, byte[] message)
    {
        var value = serializer.Deserialize<TOld>(message);
        Check<TOld, TNew>(value!, serializer.Deserialize<TNew>(message));

        return ValueDescriber.Describe(typeof(TOld), value);
    }
}
