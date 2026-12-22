#if !NET6_0_OR_GREATER || STRINGLET_NETSTANDARD
using CsCheck;

namespace Stringlets.Tests;

/// <summary>
/// The netstandard2.0 build reads a Stringlet's own string through the string indexer where the runtime's span is slow
/// (.NET Framework), and through spans elsewhere (change netframework-fast-path, design D2). Both paths of each
/// algorithm must give the same answer for the same characters, or a key added as a slice would not be found by a span
/// lookup. These tests call both paths directly, so they check the string path on .NET Core runtimes too.
/// </summary>
public class StringPathHashingTests
{
    private static readonly string[] Pieces =
    {
        "a", "A", "z", "Z", "_", "@", "`", "{", " ", "\t", "\0", "é", "É", "ı", "İ", "ſ", "K", "ß", "中", "\uD83D\uDE00", "\uD83D", "\uDE00",
    };

    // Strings of 0-64 chars built from tricky pieces, with a slice taken from anywhere in them. Short and odd lengths
    // are frequent, since the hashes read pairs and quads of chars and handle the tail separately.
    private static readonly Gen<(string Text, int Start, int Length)> SlicedText =
        Gen.Frequency(
                (3, Gen.Int[0, Pieces.Length - 1].Array[0, 4]),
                (2, Gen.Int[0, Pieces.Length - 1].Array[0, 40]))
            .Select(ix => string.Concat(ix.Select(i => Pieces[i])))
            .SelectMany(text => Gen.Int[0, text.Length].SelectMany(start =>
                Gen.Int[0, text.Length - start].Select(length => (text, start, length))));

    [Test]
    public async Task DictionaryFastHashesAgree()
    {
        SlicedText.Sample(t =>
        {
            ReadOnlySpan<char> span = t.Text.AsSpan(t.Start, t.Length);
            return DictionaryHashing.FastOrdinal(span) == DictionaryHashing.FastOrdinal(t.Text, t.Start, t.Length)
                && DictionaryHashing.FastIgnoreCase(span) == DictionaryHashing.FastIgnoreCase(t.Text, t.Start, t.Length);
        }, iter: 20_000);
        await Assert.That(DictionaryHashing.FastOrdinal("abc", 0, 0)).IsEqualTo(DictionaryHashing.FastOrdinal(ReadOnlySpan<char>.Empty));
    }

    [Test]
    public async Task DictionaryEqualityAgrees()
    {
        Gen.Select(SlicedText, SlicedText).Sample((a, b) =>
        {
            // Compare equal-length windows, as the dictionary does after checking lengths.
            int length = Math.Min(a.Length, b.Length);
            foreach (bool ignoreCase in new[] { false, true })
            {
                bool viaSpan = DictionaryHashing.Equal(a.Text.AsSpan(a.Start, length), b.Text.AsSpan(b.Start, length), ignoreCase);
                bool viaString = DictionaryHashing.Equal(a.Text, a.Start, b.Text, b.Start, length, ignoreCase);
                if (viaSpan != viaString) return false;
            }
            return true;
        }, iter: 20_000);

        // Equal slices of every length on both sides of the cutoff between the indexer loop and SequenceEqual.
        string text = new string('x', 100) + "y";
        for (int length = 0; length <= 64; length++)
        {
            await Assert.That(DictionaryHashing.Equal(text, 0, text, 1, length, ignoreCase: false)).IsTrue();
            await Assert.That(DictionaryHashing.Equal(text, 0, text, 101 - length, length, ignoreCase: false)).IsEqualTo(length == 0);
        }
    }

    [Test]
    public async Task LegacyHashesAgree()
    {
        SlicedText.Sample(t =>
        {
            ReadOnlySpan<char> span = t.Text.AsSpan(t.Start, t.Length);
            return StringletHashing.Legacy64(span) == StringletHashing.Legacy64(t.Text, t.Start, t.Length)
                && StringletHashing.Legacy32(span) == StringletHashing.Legacy32(t.Text, t.Start, t.Length);
        }, iter: 20_000);

        // A '\0' stops the 64-bit port, like the null-terminated original; the slice must not read past its end either.
        string withNul = "ab\0cd";
        await Assert.That(StringletHashing.Legacy64(withNul, 0, 5)).IsEqualTo(StringletHashing.Legacy64(withNul.AsSpan()));
        await Assert.That(StringletHashing.Legacy64("abcdef", 1, 3)).IsEqualTo(StringletHashing.Legacy64("bcd".AsSpan()));
        await Assert.That(StringletHashing.Legacy32("abcdef", 1, 3)).IsEqualTo(StringletHashing.Legacy32("bcd".AsSpan()));
    }

    [Test]
    public async Task PoolSeededHashesAgree()
    {
        var ordinal = new StringletPool();
        var ignoreCase = new StringletPool(StringComparison.OrdinalIgnoreCase);
        SlicedText.Sample(t =>
        {
            ReadOnlySpan<char> span = t.Text.AsSpan(t.Start, t.Length);
            return ordinal.SeededHash(span) == ordinal.SeededHash(t.Text, t.Start, t.Length)
                && ignoreCase.SeededHash(span) == ignoreCase.SeededHash(t.Text, t.Start, t.Length);
        }, iter: 20_000);
        await Assert.That(ordinal.SeededHash("abc", 1, 0)).IsEqualTo(ordinal.SeededHash(ReadOnlySpan<char>.Empty));
    }
}
#endif
