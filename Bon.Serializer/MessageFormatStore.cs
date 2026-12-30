using System.Runtime.CompilerServices;

namespace Bon.Serializer;

/// <summary>
/// Contains for every type that has been serialized or deserialized an instance of <see cref="MessageFormat{T}"/>.
/// This is used for every message. An array is used because that is faster than a dictionary.
/// </summary>
internal sealed class MessageFormatStore(SchemaStore schemaStore, bool selfContained)
{
    private static int _typeCount;

    private readonly Lock _lock = new();

    /// <summary>
    /// The position of a type is <see cref="TypeIndex{T}.Value"/>. The array is replaced by a larger one if a type does not fit.
    /// </summary>
    private object?[] _formats = new object?[16];

    public MessageFormat<T> Get<T>()
    {
        var formats = _formats;
        var index = TypeIndex<T>.Value;

        // The JIT compiler cannot remove the check of a normal cast, although it always succeeds.
        return index < formats.Length && formats[index] is { } format ? Unsafe.As<MessageFormat<T>>(format) : Add<T>(index);
    }

    private MessageFormat<T> Add<T>(int index)
    {
        var newFormat = new MessageFormat<T>(schemaStore.GetOrAddSchema(typeof(T)), selfContained);

        lock (_lock)
        {
            if (index >= _formats.Length)
            {
                var formats = new object?[Math.Max(index + 1, 2 * _formats.Length)];
                _formats.CopyTo(formats, 0);
                _formats = formats;
            }

            return (MessageFormat<T>)(_formats[index] ??= newFormat);
        }
    }

    /// <summary>
    /// Every type gets its own number, which is the same for all serializers.
    /// </summary>
    private static class TypeIndex<T>
    {
        public static readonly int Value = Interlocked.Increment(ref _typeCount) - 1;
    }
}
