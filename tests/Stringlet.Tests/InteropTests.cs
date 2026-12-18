using System.Globalization;

namespace Stringlets.Tests;

public class InteropTests
{
    private static readonly Stringlet Word = new Stringlet("The Quick Brown").Substring(4).Substring(1, 6);

    [Test]
    public async Task InterpolationFormatsTheView()
    {
        await Assert.That($"[{Word}]").IsEqualTo("[uick B]");
        await Assert.That($"[{Word,8}]").IsEqualTo("[  uick B]");
        await Assert.That($"[{default(Stringlet)}]").IsEqualTo("[]");
        await Assert.That(string.Format(CultureInfo.InvariantCulture, "{0}", Word)).IsEqualTo("uick B");
        IFormattable f = Word;
        await Assert.That(f.ToString(null, CultureInfo.InvariantCulture)).IsEqualTo("uick B");
    }

#if NET6_0_OR_GREATER && !STRINGLET_NETSTANDARD
    [Test]
    public async Task SpanFormattable()
    {
        ISpanFormattable f = Word;
        char[] small = new char[3];
        char[] big = new char[10];
        bool tooSmall = f.TryFormat(small, out int w1, default, null);
        bool ok = f.TryFormat(big, out int w2, default, null);
        await Assert.That(tooSmall).IsFalse();
        await Assert.That(w1).IsEqualTo(0);
        await Assert.That(ok).IsTrue();
        await Assert.That(new string(big, 0, w2)).IsEqualTo("uick B");
    }

    [Test]
    public async Task InterpolationHoleDoesNotAllocate()
    {
        Stringlet word = Word;
        long bytes = Allocations.Measure(() =>
        {
            Span<char> buffer = stackalloc char[32];
            bool ok = buffer.TryWrite($"[{word}]", out int length);
            GC.KeepAlive(word.OriginalString);
            if (!ok || length != 8) throw new InvalidOperationException();
        });
        await Assert.That(bytes).IsEqualTo(0);
    }

    private sealed record Dto(Stringlet Name, Stringlet Missing, Stringlet Empty);

    [Test]
    public async Task JsonRoundTrip()
    {
        var dto = new Dto(Word, default, Stringlet.Empty);
        string json = System.Text.Json.JsonSerializer.Serialize(dto);
        await Assert.That(json).IsEqualTo("{\"Name\":\"uick B\",\"Missing\":null,\"Empty\":\"\"}");
        Dto back = System.Text.Json.JsonSerializer.Deserialize<Dto>(json)!;
        await Assert.That(back.Name == "uick B").IsTrue();
        await Assert.That(back.Missing.IsNull).IsTrue();
        await Assert.That(back.Empty.IsNull).IsFalse();
        await Assert.That(back.Empty.Length).IsEqualTo(0);
    }

    [Test]
    public async Task JsonDictionaryKeysAndErrors()
    {
        var map = new System.Collections.Generic.Dictionary<Stringlet, int> { [Word] = 1 };
        string json = System.Text.Json.JsonSerializer.Serialize(map);
        await Assert.That(json).IsEqualTo("{\"uick B\":1}");
        var back = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<Stringlet, int>>(json)!;
        await Assert.That(back["uick B"]).IsEqualTo(1);
        await Assert.That(() => System.Text.Json.JsonSerializer.Deserialize<Stringlet>("42")).Throws<System.Text.Json.JsonException>();
    }

    [Test]
    public async Task Runes()
    {
        Stringlet s = new("x\uD83D\uDE00ax", 1, 3);
        System.Text.Rune[] runes = s.EnumerateRunes().ToArray();
        await Assert.That(runes.Length).IsEqualTo(2);
        await Assert.That(runes[0].Value).IsEqualTo(0x1F600);
        await Assert.That(runes.SequenceEqual("\uD83D\uDE00a".EnumerateRunes())).IsTrue();
    }
#endif
}
