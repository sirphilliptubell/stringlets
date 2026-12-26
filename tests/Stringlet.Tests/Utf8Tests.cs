using System.Collections.Generic;
using System.Text;
#if NET8_0_OR_GREATER
using System.Text.Unicode;
#endif

namespace Stringlets.Tests;

/// <summary>UTF-8 output (spec: utf8-output). Every result must equal <see cref="Encoding.UTF8"/> on the same text.</summary>
public class Utf8Tests
{
    /// <summary>1-, 2-, 3- and 4-byte characters, their boundaries, and surrogates in every arrangement.</summary>
    private const string Alphabet = "a\u007F\u0080\u00E9\u07FF\u0800\u20AC\uFFFF\uD83D\uDE00\uD800\uDFFF\uDBFF\uDC00";

    private static readonly Gen<string> Text = Gen.String[Gen.Char[Alphabet], 0, 40];

    private static readonly Gen<Slice> Slices =
        Text.SelectMany(src => Gen.Int[0, src.Length].SelectMany(a => Gen.Int[0, src.Length - a].Select(n => new Slice(src, a, n))));

    private static string Hex(ReadOnlySpan<byte> bytes) => string.Join(" ", bytes.ToArray().Select(b => b.ToString("X2")));

    private static byte[] Oracle(string s) => Encoding.UTF8.GetBytes(s);

    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task MixedWidthByteCount()
    {
        await Assert.That(((Stringlet)"a\u00E9\u20AC\uD83D\uDE00").GetUtf8ByteCount()).IsEqualTo(10);
    }

    [Test]
    public async Task EmptyAndNullState()
    {
        foreach (Stringlet s in new[] { default, Stringlet.Empty, new Stringlet("abc", 1, 0) })
        {
            await Assert.That(s.GetUtf8ByteCount()).IsEqualTo(0);
            await Assert.That(s.ToUtf8Bytes().Length).IsEqualTo(0);
            await Assert.That(s.TryEncodeToUtf8(Span<byte>.Empty, out int written)).IsTrue();
            await Assert.That(written).IsEqualTo(0);
        }
        await Assert.That(new StringletBuilder().ToUtf8Bytes().Length).IsEqualTo(0);
    }

    [Test]
    public async Task SliceOfLongerString()
    {
        Stringlet s = new("un café noir", 3, 4);
        byte[] buffer = new byte[16];
        await Assert.That(s.TryEncodeToUtf8(buffer, out int written)).IsTrue();
        await Assert.That(written).IsEqualTo(5);
        await Assert.That(Hex(buffer.AsSpan(0, written))).IsEqualTo("63 61 66 C3 A9");
        await Assert.That(s.EncodeToUtf8(buffer)).IsEqualTo(s.GetUtf8ByteCount());
        await Assert.That(Hex(new Stringlet("the cat sat", 4, 3).ToUtf8Bytes())).IsEqualTo("63 61 74");
    }

    [Test]
    public async Task ShortDestinationIsLeftUnchanged()
    {
        Stringlet s = "\u00E9";
        byte[] buffer = { 0xFF };
        await Assert.That(s.TryEncodeToUtf8(buffer, out int written)).IsFalse();
        await Assert.That(written).IsEqualTo(0);
        await Assert.That(buffer[0]).IsEqualTo((byte)0xFF);
        await Assert.That(() => s.EncodeToUtf8(buffer)).Throws<ArgumentException>();
        await Assert.That(buffer[0]).IsEqualTo((byte)0xFF);
    }

    [Test]
    public async Task UnpairedSurrogatesBecomeReplacementCharacters()
    {
        await Assert.That(Hex(((Stringlet)"a\uD83D").ToUtf8Bytes())).IsEqualTo("61 EF BF BD");
        Stringlet lowHalf = new("\uD83D\uDE00x", 1, 2);
        await Assert.That(Hex(lowHalf.ToUtf8Bytes())).IsEqualTo("EF BF BD 78");
        await Assert.That(lowHalf.GetUtf8ByteCount()).IsEqualTo(4);
    }

    [Test]
    public async Task BuilderEncodesSplitPairAsOneCharacter()
    {
        // Pieces longer than the copy threshold are referenced, so the pair is split across two pieces.
        string before = new string('a', 40) + "\uD83D", after = "\uDE00" + new string('b', 40);
        var b = new StringletBuilder().Append(before).Append(after);
        int pieces = 0;
        foreach (ReadOnlyMemory<char> _ in b.GetChunks()) pieces++;
        await Assert.That(pieces).IsEqualTo(2);
        await Assert.That(b.ToUtf8Bytes()).IsEquivalentTo(Oracle(before + after));
        await Assert.That(b.GetUtf8ByteCount()).IsEqualTo(84);

        var small = new StringletBuilder().Append("\uD83D").Append("\uDE00");
        await Assert.That(Hex(small.ToUtf8Bytes())).IsEqualTo("F0 9F 98 80");
    }

    [Test]
    [Arguments(255, 300)] // pair straddles the window's end
    [Arguments(254, 300)]
    [Arguments(299, 300)] // long piece ending with a high surrogate, then a long piece
    [Arguments(10, 5)]
    public async Task BuilderWindowBoundaries(int before, int after)
    {
        string first = new string('\u00E9', before) + "\uD83D", second = "\uDE00" + new string('a', after);
        string lone = new string('b', before) + "\uD83D";
        foreach (string[] pieces in new[] { new[] { first, second }, new[] { lone, lone }, new[] { first + second }, new[] { first, "\uDE00", second } })
        {
            var b = new StringletBuilder();
            foreach (string p in pieces) b.Append(p);
            byte[] expected = Oracle(string.Concat(pieces));
            await Assert.That(b.GetUtf8ByteCount()).IsEqualTo(expected.Length);
            await Assert.That(b.ToUtf8Bytes()).IsEquivalentTo(expected);
        }
    }

    [Test]
    public async Task LargeTextsMatch()
    {
        // Past the sizes ToUtf8Bytes stages in a stack or pooled buffer, so the count-then-encode path runs.
        string unit = "ab\u00E9\u20AC\uD83D\uDE00\uD800 ";
        string text = string.Concat(Enumerable.Repeat(unit, 400_000 / unit.Length + 1));
        Stringlet slice = new(text, 1, 1000);
        await Assert.That(slice.ToUtf8Bytes()).IsEquivalentTo(Oracle(slice.ToString()));
        using var b = new StringletBuilder();
        for (int i = 0; i + 1000 <= text.Length; i += 1000) b.Append(new Stringlet(text, i, 1000));
        byte[] expected = Oracle(b.ToString());
        await Assert.That(b.Length).IsGreaterThan(1024 * 1024 / 3);
        await Assert.That(b.ToUtf8Bytes().SequenceEqual(expected)).IsTrue();
        await Assert.That(b.GetUtf8ByteCount()).IsEqualTo(expected.Length);
    }

    [Test]
    public async Task BuilderShortDestination()
    {
        var b = new StringletBuilder().Append(new string('\u00E9', 40)).Append("x");
        byte[] buffer = new byte[80];
        buffer.AsSpan().Fill(0xFF);
        await Assert.That(b.TryEncodeToUtf8(buffer, out int written)).IsFalse();
        await Assert.That(written).IsEqualTo(0);
        await Assert.That(buffer.All(x => x == 0xFF)).IsTrue();
        await Assert.That(() => b.EncodeToUtf8(buffer)).Throws<ArgumentException>();
        await Assert.That(b.EncodeToUtf8(new byte[81])).IsEqualTo(81);
    }

    [Test]
    public async Task ValueBuilderMembers()
    {
        var v = new ValueStringletBuilder(4);
        v.Append("caf\u00E9 \uD83D");
        byte[] expected = Oracle("caf\u00E9 \uD83D");
        int count = v.GetUtf8ByteCount();
        byte[] array = v.ToUtf8Bytes();
        byte[] buffer = new byte[count];
        bool ok = v.TryEncodeToUtf8(buffer, out int written);
        bool shortOk = v.TryEncodeToUtf8(new byte[count - 1], out int shortWritten);
        v.Dispose();
        await Assert.That(count).IsEqualTo(expected.Length);
        await Assert.That(array).IsEquivalentTo(expected);
        await Assert.That(ok && written == count).IsTrue();
        await Assert.That(buffer).IsEquivalentTo(expected);
        await Assert.That(shortOk || shortWritten != 0).IsFalse();
    }

    /// <summary>
    /// .NET Framework encodes ASCII four and eight characters at a time, and counts four of any kind: put every kind of character, and every arrangement of
    /// surrogates, at every position of texts around that size, with an exact, a too-short and a roomy destination.
    /// </summary>
    [Test]
    public void EveryKindOfCharacterAtEveryPosition()
    {
        string[] kinds = { "", "\u007F", "\u0080", "\u07FF", "\u0800", "\uD7FF", "\uE000", "\uFFFF", "\uD83D\uDE00", "\uD800", "\uDFFF", "\uDE00\uD83D", "\uD83D\uD83D\uDE00" };
        foreach (string kind in kinds)
        {
            for (int before = 0; before <= 17; before++)
            {
                for (int after = 0; after <= 9; after++)
                {
                    string text = "abcdefghiabcdefgh".Substring(0, before) + kind + "jklmnopqr".Substring(0, after);
                    // A surrogate just outside the view must not pair with one inside it.
                    Stringlet view = new("\uD83D" + text + "\uDE00", 1, text.Length);
                    byte[] expected = Oracle(text);
                    foreach (int length in new[] { expected.Length, expected.Length + 1, text.Length * 3 + 5 })
                    {
                        byte[] buffer = Enumerable.Repeat((byte)0xAA, length).ToArray();
                        if (!view.TryEncodeToUtf8(buffer, out int written) || written != expected.Length
                            || !buffer.AsSpan(0, written).SequenceEqual(expected) || buffer.Skip(written).Any(x => x != 0xAA))
                        {
                            throw new InvalidOperationException($"{Slice.Escape(text)}: length {length} wrote {Hex(buffer)}");
                        }
                    }
                    if (view.GetUtf8ByteCount() != expected.Length || !view.ToUtf8Bytes().SequenceEqual(expected))
                    {
                        throw new InvalidOperationException($"{Slice.Escape(text)}: {view.GetUtf8ByteCount()} bytes, {Hex(view.ToUtf8Bytes())}");
                    }
                    if (expected.Length == 0) continue;
                    byte[] small = Enumerable.Repeat((byte)0xAA, expected.Length - 1).ToArray();
                    if (view.TryEncodeToUtf8(small, out int none) || none != 0 || small.Any(x => x != 0xAA))
                    {
                        throw new InvalidOperationException($"{Slice.Escape(text)}: a short destination was accepted or changed");
                    }
                }
            }
        }
    }

    /// <summary>.NET Framework pins a value builder's text from 48 characters on: lengths on both sides of that.</summary>
    [Test]
    public void ValueBuilderEncodesAroundThePinningThreshold()
    {
        foreach (string unit in new[] { "abcdefg", "a\u00E9b\u20ACc", "ab\uD83D\uDE00", "x\uD800" })
        {
            string text = string.Concat(Enumerable.Repeat(unit, 40));
            foreach (int n in new[] { 46, 47, 48, 49, 50, 51, 52, 79 })
            {
                byte[] expected = Oracle(text.Substring(0, n));
                foreach (int length in new[] { expected.Length - 1, expected.Length, n * 3 })
                {
                    byte[] buffer = Enumerable.Repeat((byte)0xAA, length).ToArray();
                    var v = new ValueStringletBuilder(8);
                    v.Append(text.Substring(0, n));
                    bool ok = v.TryEncodeToUtf8(buffer, out int written);
                    v.Dispose();
                    bool fits = length >= expected.Length;
                    if (ok != fits || written != (fits ? expected.Length : 0) || !buffer.AsSpan(0, written).SequenceEqual(expected.AsSpan(0, written))
                        || buffer.Skip(written).Any(x => x != 0xAA))
                    {
                        throw new InvalidOperationException($"{Slice.Escape(unit)} x {n}: length {length} wrote {written}: {Hex(buffer)}");
                    }
                }
            }
        }
    }

    // ---- Properties against Encoding.UTF8 ----

    [Test]
    public void StringletMatchesEncodingUtf8() => Slices.Sample(s =>
    {
        byte[] expected = Oracle(s.Str);
        Stringlet view = s.View;
        if (view.GetUtf8ByteCount() != expected.Length) throw new InvalidOperationException($"{s}: count");
        if (!view.ToUtf8Bytes().SequenceEqual(expected)) throw new InvalidOperationException($"{s}: ToUtf8Bytes");
        for (int length = 0; length <= expected.Length + 1; length++)
        {
            byte[] buffer = Enumerable.Repeat((byte)0xAA, length).ToArray();
            bool ok = view.TryEncodeToUtf8(buffer, out int written);
            bool fits = length >= expected.Length;
            if (ok != fits) throw new InvalidOperationException($"{s}: length {length} returned {ok}");
            if (fits ? written != expected.Length || !buffer.AsSpan(0, written).SequenceEqual(expected)
                     : written != 0 || buffer.Any(x => x != 0xAA))
            {
                throw new InvalidOperationException($"{s}: length {length} wrote {Hex(buffer)}");
            }
        }
    });

    /// <summary>
    /// A text cut into pieces, so some are copied and some referenced, and pairs land on the cuts. Long pieces cross the
    /// builder's 256-char encoding window and take its in-place path.
    /// </summary>
    private static readonly Gen<List<string>> Pieces = Gen.OneOf(
        Gen.String[Gen.Char[Alphabet], 0, 80].List[0, 6],
        Gen.String[Gen.Char[Alphabet], 0, 600].List[0, 4]);

    [Test]
    public void BuildersMatchEncodingUtf8() => Pieces.Sample(pieces =>
    {
        string text = string.Concat(pieces);
        byte[] expected = Oracle(text);
        var b = new StringletBuilder();
        for (int i = 0; i < pieces.Count; i++)
        {
            if (i % 2 == 0) b.Append(pieces[i]);
            else b.Append(new Stringlet("<" + pieces[i] + ">", 1, pieces[i].Length));
        }
        var v = new ValueStringletBuilder(8);
        foreach (string p in pieces) v.Append(p);
        int vCount = v.GetUtf8ByteCount();
        byte[] vBytes = v.ToUtf8Bytes();
        v.Dispose();

        string where = string.Join(" | ", pieces.Select(Slice.Escape));
        if (b.GetUtf8ByteCount() != expected.Length || vCount != expected.Length) throw new InvalidOperationException($"{where}: count");
        if (!b.ToUtf8Bytes().SequenceEqual(expected) || !vBytes.SequenceEqual(expected)) throw new InvalidOperationException($"{where}: bytes");
        byte[] exact = new byte[expected.Length];
        if (!b.TryEncodeToUtf8(exact, out int written) || written != expected.Length || !exact.SequenceEqual(expected))
        {
            throw new InvalidOperationException($"{where}: TryEncodeToUtf8");
        }
        if (expected.Length > 0 && b.TryEncodeToUtf8(new byte[expected.Length - 1], out _)) throw new InvalidOperationException($"{where}: short");
    });

#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
    // ---- IUtf8SpanFormattable ----

    [Test]
    public async Task Utf8TryWriteFormatsStringlet()
    {
        Stringlet s = new("x\u00E9x", 1, 1);
        byte[] buffer = new byte[8];
        await Assert.That(Utf8.TryWrite(buffer, $"[{s}]", out int written)).IsTrue();
        await Assert.That(Hex(buffer.AsSpan(0, written))).IsEqualTo("5B C3 A9 5D");
    }

    [Test]
    public async Task Utf8FormatIgnoresFormatAndFailsWhenShort()
    {
        IUtf8SpanFormattable s = (Stringlet)"ab\u00E9";
        byte[] buffer = new byte[8];
        await Assert.That(s.TryFormat(buffer, out int written, "U", null)).IsTrue();
        await Assert.That(Hex(buffer.AsSpan(0, written))).IsEqualTo("61 62 C3 A9");
        await Assert.That(s.TryFormat(new byte[3], out int shortWritten, default, null)).IsFalse();
        await Assert.That(shortWritten).IsEqualTo(0);
    }
#endif

#if NET8_0_OR_GREATER
    // ---- Allocations ----

    private static readonly string Source = "prefix " + new string('a', 50) + " caf\u00E9 \uD83D\uDE00 " + new string('b', 40) + " suffix";
    private static readonly byte[] Buffer = new byte[512];
    private static StringletBuilder NewBuilder() => new StringletBuilder()
        .Append(Source.Substring(0, 60)).Append(Source.AsSpan(60, 10)).Append(new Stringlet(Source, 70, Source.Length - 70));
    private static bool s_sink;
    private static byte[]? s_bytes;

    private static async Task AssertNoAllocation(Func<bool> encode)
    {
        await Assert.That(Allocations.Measure(() => s_sink = encode())).IsEqualTo(0);
        await Assert.That(encode()).IsTrue();
    }

    [Test]
    public Task StringletEncodingDoesNotAllocate() => AssertNoAllocation(() =>
    {
        Stringlet s = new(Source, 3, Source.Length - 6);
        return s.GetUtf8ByteCount() > 0 && s.TryEncodeToUtf8(Buffer, out int n) && n > 0;
    });

    [Test]
    public async Task BuilderEncodingDoesNotAllocate()
    {
        using StringletBuilder built = NewBuilder();
        await AssertNoAllocation(() => built.GetUtf8ByteCount() > 0 && built.TryEncodeToUtf8(Buffer, out int n) && n > 0);
    }

    [Test]
    public Task ValueBuilderEncodingDoesNotAllocate() => AssertNoAllocation(() =>
    {
        var v = new ValueStringletBuilder(stackalloc char[128]);
        v.Append(new Stringlet(Source, 0, 100));
        bool ok = v.GetUtf8ByteCount() > 0 && v.TryEncodeToUtf8(Buffer, out int n) && n > 0;
        v.Dispose();
        return ok;
    });

#if !STRINGLET_NETSTANDARD
    [Test]
    public Task Utf8TryWriteDoesNotAllocate() => AssertNoAllocation(() =>
    {
        Stringlet s = new(Source, 7, 50);
        return Utf8.TryWrite(Buffer, $"{s}:{s}", out int n) && n == 101;
    });
#endif

    [Test]
    public async Task ToUtf8BytesAllocatesOnlyTheResult()
    {
        // Source[0..100) holds 2-, 3- and 4-byte characters, so the array is longer than the view.
        Stringlet view = new(Source, 0, 100);
        long array = Allocations.Measure(() => s_bytes = new byte[view.GetUtf8ByteCount()]);
        await Assert.That(Allocations.Measure(() => s_bytes = view.ToUtf8Bytes())).IsEqualTo(array);
        using StringletBuilder built = NewBuilder();
        long builtArray = Allocations.Measure(() => s_bytes = new byte[built.GetUtf8ByteCount()]);
        await Assert.That(Allocations.Measure(() => s_bytes = built.ToUtf8Bytes())).IsEqualTo(builtArray);
    }
#endif
}
