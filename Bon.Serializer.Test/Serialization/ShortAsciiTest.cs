using System.Text;

namespace Bon.Serializer.Test.Serialization;

public sealed class ShortAsciiTest
{
    public static TheoryData<int> Lengths => [.. Enumerable.Range(0, 130)];

    [Theory]
    [MemberData(nameof(Lengths))]
    public void Ascii(int length)
    {
        // Contains all 128 characters if the text is long enough.
        var text = string.Concat(Enumerable.Range(0, length).Select(i => (char)(127 - i % 128)));
        var expected = Encoding.UTF8.GetBytes(text);
        var bytes = new byte[length + 2];

        Assert.True(ShortAscii.TryWrite(text, bytes.AsSpan(1, length)));
        Assert.Equal([0, .. expected, 0], bytes);
        Assert.Equal(text, ShortAscii.TryRead(expected));
    }

    [Theory]
    [MemberData(nameof(Lengths))]
    public void NotAscii(int length)
    {
        for (var i = 0; i < length; i++)
        {
            // The last two characters have a low byte that looks like ASCII.
            foreach (var character in "\u0080\u00FF\u0100\u8000")
            {
                var text = new string('a', i) + character + new string('b', length - i - 1);

                Assert.False(ShortAscii.TryWrite(text, new byte[length]));
            }

            foreach (var value in new byte[] { 128, 255 })
            {
                var bytes = new byte[length];
                bytes[i] = value;

                Assert.Null(ShortAscii.TryRead(bytes));
            }
        }
    }
}
