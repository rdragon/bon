namespace Bon.Fuzz.Test;

/// <summary>
/// Changes random bytes, and checks that reading the result does no harm. It can give wrong values, because most damage gives another
/// valid message. An endless loop or a stack overflow is not reported as a failure, but the test run hangs or crashes.
/// </summary>
internal static class CorruptData
{
    /// <summary>
    /// The messages and layout files in these tests are a few kilobytes, and reading them normally allocates about 1 MB at most.
    /// </summary>
    private const int MaxAllocatedBytes = 20_000_000;

    public static byte[] Create(byte[] bytes, Random random)
    {
        var result = bytes.ToArray();

        for (var count = random.Next(1, 4); count > 0; count--)
        {
            // The header is at the start. It is only a small part of most messages, but it determines how the rest is read.
            var index = random.Next(random.Next(3) == 0 ? Math.Min(result.Length, 40) : result.Length);
            result[index] = random.Next(4) switch
            {
                0 => 0,
                1 => 255,
                2 => (byte)(result[index] ^ (1 << random.Next(8))),
                _ => (byte)random.Next(256),
            };
        }

        return result;
    }

    /// <summary>
    /// Returns whether the action succeeded. Throws if it failed with an exception that invalid data should not cause, or if it allocated
    /// too much memory.
    /// </summary>
    public static bool TryRead(byte[] bytes, Action action)
    {
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var success = false;

        try
        {
            action();
            success = true;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
        }
        catch (Exception exception)
        {
            throw new UnexpectedValueException($"Unexpected exception for the data {Convert.ToBase64String(bytes)}:\n{exception}");
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        return allocated <= MaxAllocatedBytes ? success :
            throw new UnexpectedValueException($"{allocated} bytes were allocated for the data {Convert.ToBase64String(bytes)}.");
    }

    /// <summary>
    /// Bon throws an <see cref="InvalidOperationException"/> if the layout file does not contain a layout. Any other one is probably a bug,
    /// because .NET also throws it for mistakes in the code, such as using the value of a nullable that is null.
    /// </summary>
    private static bool IsExpected(Exception exception) =>
        exception is EndOfStreamException or DeserializationFailedException ||
        exception is InvalidOperationException && exception.Message.StartsWith("No layout with ID ", StringComparison.Ordinal);
}
