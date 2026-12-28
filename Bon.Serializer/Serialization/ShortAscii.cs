using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Bon.Serializer.Serialization;

/// <summary>
/// Converts between text and ASCII bytes. For a short text this is a lot faster than <see cref="Encoding"/>, and most strings
/// are short and only contain ASCII characters.
///
/// Eight characters are converted at once. If the length is not a multiple of eight, then the last eight characters are converted
/// separately, which overlap with the characters before them. The same is done with four characters if there are fewer than eight.
/// </summary>
internal static class ShortAscii
{
    private const int MaxAscii = 127;

    /// <summary>
    /// Writes one byte per character. There must be at least as many bytes as characters.
    /// Returns false if not all characters are ASCII. The bytes should then be ignored.
    /// </summary>
    public static bool TryWrite(ReadOnlySpan<char> text, Span<byte> bytes)
    {
        var length = text.Length;

        if (length < 4)
        {
            var bits = 0;

            for (var i = 0; i < length; i++)
            {
                bits |= text[i];
                bytes[i] = (byte)text[i];
            }

            return bits <= MaxAscii;
        }

        ref var source = ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(text));
        ref var destination = ref MemoryMarshal.GetReference(bytes);
        Vector128<ushort> allBits;

        if (length < 8)
        {
            allBits = Vector128.Create(Read<ulong>(ref source, 0), Read<ulong>(ref source, 2 * (length - 4))).AsUInt16();
            var result = Vector128.Narrow(allBits, allBits).AsUInt32();
            Write(ref destination, 0, result[0]);
            Write(ref destination, length - 4, result[1]);
        }
        else
        {
            allBits = WriteEight(ref source, ref destination, length - 8);

            for (var i = 0; i < length - 8; i += 8)
            {
                allBits |= WriteEight(ref source, ref destination, i);
            }
        }

        return (allBits & Vector128.Create(unchecked((ushort)~MaxAscii))) == Vector128<ushort>.Zero;

        static Vector128<ushort> WriteEight(ref byte source, ref byte destination, int index)
        {
            var characters = Read<Vector128<ushort>>(ref source, 2 * index);
            Write(ref destination, index, Vector128.Narrow(characters, characters).GetLower());

            return characters;
        }
    }

    /// <summary>
    /// Returns null if not all bytes are ASCII.
    /// </summary>
    public static string? TryRead(ReadOnlySpan<byte> bytes) =>
        IsAscii(bytes) ? string.Create(bytes.Length, bytes, static (text, bytes) => Read(bytes, text)) : null;

    private static bool IsAscii(ReadOnlySpan<byte> bytes)
    {
        var length = bytes.Length;
        ref var source = ref MemoryMarshal.GetReference(bytes);
        ulong allBits = 0;

        if (length < 4)
        {
            foreach (var b in bytes)
            {
                allBits |= b;
            }
        }
        else if (length < 8)
        {
            allBits = Read<uint>(ref source, 0) | Read<uint>(ref source, length - 4);
        }
        else
        {
            allBits = Read<ulong>(ref source, length - 8);

            for (var i = 0; i < length - 8; i += 8)
            {
                allBits |= Read<ulong>(ref source, i);
            }
        }

        return (allBits & 0x8080_8080_8080_8080) == 0;
    }

    private static void Read(ReadOnlySpan<byte> bytes, Span<char> text)
    {
        var length = bytes.Length;

        if (length < 4)
        {
            for (var i = 0; i < length; i++)
            {
                text[i] = (char)bytes[i];
            }

            return;
        }

        ref var source = ref MemoryMarshal.GetReference(bytes);
        ref var destination = ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(text));

        if (length < 8)
        {
            var characters = Vector128.WidenLower(
                Vector128.Create(Read<uint>(ref source, 0), Read<uint>(ref source, length - 4), 0, 0).AsByte()).AsUInt64();

            Write(ref destination, 0, characters[0]);
            Write(ref destination, 2 * (length - 4), characters[1]);
            return;
        }

        ReadEight(ref source, ref destination, length - 8);

        for (var i = 0; i < length - 8; i += 8)
        {
            ReadEight(ref source, ref destination, i);
        }

        static void ReadEight(ref byte source, ref byte destination, int index) =>
            Write(ref destination, 2 * index, Vector128.WidenLower(Vector128.CreateScalar(Read<ulong>(ref source, index)).AsByte()));
    }

    private static T Read<T>(ref byte source, int offset) => Unsafe.ReadUnaligned<T>(ref Unsafe.Add(ref source, offset));

    private static void Write<T>(ref byte destination, int offset, T value) =>
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref destination, offset), value);
}
