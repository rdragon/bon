namespace Bon.Serializer;

/// <summary>
/// The options of a <see cref="BonSerializer"/>.
/// </summary>
public sealed class BonSerializerOptions
{
    /// <summary>
    /// The largest number of different elements of a set, or keys of a dictionary, that may end up in the same bucket of its hash table when
    /// a message is deserialized. If there are more then a <see cref="DeserializationFailedException"/> is thrown.
    /// Set this, for example to 100, if the messages come from an untrusted source. Otherwise a sender can choose elements that make reading
    /// a set or dictionary extremely slow.
    /// By default there is no limit, because valid elements with poor hash codes can also exceed it.
    /// </summary>
    public int? MaxCollisions
    {
        get;
        init
        {
            if (value is int limit)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit, nameof(MaxCollisions));
            }

            field = value;
        }
    }

    /// <summary>
    /// If true then a <see cref="Guid"/> is written with the schema of a byte array instead of its own schema type.
    /// Set this to true as long as there are applications that use the same layout file or messages with a version of Bon that
    /// does not know the schema type <see cref="SchemaType.Guid"/>.
    /// Both formats can always be read, but a byte array cannot be read as a string.
    /// </summary>
    public bool WriteGuidAsByteArray { get; init; }
}
