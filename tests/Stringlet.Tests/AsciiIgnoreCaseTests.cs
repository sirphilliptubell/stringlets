using System.Collections.Generic;

namespace Stringlets.Tests;

/// <summary>
/// Ordinal ignore-case members on mostly-ASCII text (spec stringlet-equality and stringlet-string-api, "... on ASCII text
/// without allocation on netstandard2.0"). The netstandard2.0 build answers ASCII text in place and falls back to the
/// runtime for anything else; these tests compare both paths with <c>string</c> on every target, .NET Framework included.
/// </summary>
public class AsciiIgnoreCaseTests
{
    private const int Iter = 2000;

    /// <summary>
    /// A slice of another source with the same text as <paramref name="s"/>, its letters' case flipped at random, and
    /// sometimes one character changed or the length changed, so equal and unequal pairs are both common.
    /// </summary>
    private static Gen<Slice> CaseVariant(Slice s) =>
        Gen.Select(Gen.Int.Uniform, Gen.Int[0, 5], Inputs.AsciiChar, Inputs.AsciiText).Select((flips, edit, c, pre) =>
        {
            char[] chars = s.Str.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (((flips >> (i & 31)) & 1) != 0 && chars[i] < 0x80 && char.IsLetter(chars[i])) chars[i] ^= (char)0x20;
            }
            string text = new(chars);
            if (edit == 1 && text.Length > 0)
            {
                int at = (flips & 0xFF) % text.Length;
                text = text.Substring(0, at) + c + text.Substring(at + 1);
            }
            if (edit == 2) text += c;
            if (edit == 3 && text.Length > 0) text = text.Substring(0, text.Length - 1);
            return new Slice(pre + text + "~", pre.Length, text.Length);
        });

    private static Gen<(Slice a, Slice b)> Pairs =>
        Inputs.AsciiSlice.SelectMany(a => Gen.OneOf(CaseVariant(a), Inputs.AsciiSlice).Select(b => (a, b)));

    [Test]
    public async Task EqualsMatchesString()
    {
        Pairs.Sample(t =>
        {
            (Slice a, Slice b) = t;
            const StringComparison c = StringComparison.OrdinalIgnoreCase;
            Diff.Same(() => a.Str.Equals(b.Str, c), () => a.View.Equals(b.View, c), () => $"{a}.Equals({b}, {c})");
            Diff.Same(() => string.Equals(a.Str, b.Str, c), () => Stringlet.Equals(a.View, b.View, c), () => $"Equals({a}, {b}, {c})");
            Diff.Same(() => StringComparer.OrdinalIgnoreCase.Equals(a.Str, b.Str), () => StringletComparer.OrdinalIgnoreCase.Equals(a.View, b.View), () => $"comparer.Equals({a}, {b})");
        }, iter: Iter);
        await Assert.That(new Stringlet("xSELECTx", 1, 6).Equals("select", StringComparison.OrdinalIgnoreCase)).IsTrue();
    }

    [Test]
    public async Task CompareMatchesString()
    {
        Pairs.Sample(t =>
        {
            (Slice a, Slice b) = t;
            const StringComparison c = StringComparison.OrdinalIgnoreCase;
            if (!TestCultures.StringMisorders(c, a.Str, b.Str)) Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str, c)), () => Math.Sign(Stringlet.Compare(a.View, b.View, c)), () => $"Compare({a}, {b}, {c})");
            if (!TestCultures.StringMisorders(c, a.Str, b.Str)) Diff.Same(() => Math.Sign(StringComparer.OrdinalIgnoreCase.Compare(a.Str, b.Str)), () => Math.Sign(StringletComparer.OrdinalIgnoreCase.Compare(a.View, b.View)), () => $"comparer.Compare({a}, {b})");
        }, iter: Iter);

        // Folding is to upper case: 'a' compares as 'A' (0x41), below '_' (0x5F).
        await Assert.That(Math.Sign(Stringlet.Compare("_", "a", StringComparison.OrdinalIgnoreCase)))
            .IsEqualTo(Math.Sign(string.Compare("_", "a", StringComparison.OrdinalIgnoreCase)));
        await Assert.That(Stringlet.Compare("_", "a", StringComparison.OrdinalIgnoreCase)).IsGreaterThan(0);
    }

    /// <summary>Each character against the next, its two cases, and one that equals nothing else: within East Asian text that means no case.</summary>
    [Test]
    public void EqualsOfEachCharacterMatchesString()
    {
        for (int c = 0x80; c < 0xFFFF; c++)
        {
            if (char.IsSurrogate((char)c)) continue;
            foreach (char other in new[] { (char)(c + 1), char.ToUpperInvariant((char)c), char.ToLowerInvariant((char)c), '\u4E00' })
            {
                string a = "ab" + (char)c + "de", b = "AB" + other + "DE";
                bool expected = string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
                if (a.AsStringlet().Equals(b.AsStringlet(), StringComparison.OrdinalIgnoreCase) != expected) throw new DiffException($"{Slice.Escape(a)} equals {Slice.Escape(b)}: expected {expected}");
            }
        }
    }

    /// <summary>
    /// Two texts that differ in one character, at each position of each length read in vectors, or only in case or length. The
    /// characters are next to the letters, differ from them by the bit that is their case, or are halves of a pair.
    /// </summary>
    [Test]
    public void CompareAndEqualsMatchStringWhereverTheDifferenceIs()
    {
        const string pattern = "Some Words[to`look{through@Z\u00E9\uD801\uDC28z";
        (char, char)[] differences =
        {
            ('a', 'A'), ('z', 'Z'), ('a', 'b'), ('Z', 'a'), ('@', '`'), ('[', '{'), ('_', 'a'), ('_', 'A'), ('0', '\u0010'), ('k', '\u212A'),
            ('\u00E9', '\u00C9'), ('\u00E9', 'e'), ('\u00F7', '\u00D7'), ('\uDC28', '\uDC00'), ('\uD801', '\uD800'), ('\u03C3', '\u03C2'),
        };
        for (int length = 0; length <= 50; length++)
        {
            string text = string.Concat(Enumerable.Repeat(pattern, 2)).Substring(0, length), upper = text.ToUpperInvariant();
            Check(text, upper);
            Check(text, upper + "x");
            Check(text + "\uDC28", upper + "\uDC00");
            for (int at = 0; at < length; at++)
            {
                foreach ((char first, char second) in differences)
                {
                    Check(text.Substring(0, at) + first + text.Substring(at + 1), upper.Substring(0, at) + second + upper.Substring(at + 1));
                }
            }
        }

        static void Check(string a, string b)
        {
            Stringlet x = new("<" + a + "a", 1, a.Length), y = new("--" + b + "b", 2, b.Length);
            int expected = Math.Sign(string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
            if (Math.Sign(Stringlet.Compare(x, y, StringComparison.OrdinalIgnoreCase)) != expected || Math.Sign(Stringlet.Compare(y, x, StringComparison.OrdinalIgnoreCase)) != -expected)
            {
                throw new DiffException($"{Slice.Escape(a)} and {Slice.Escape(b)}, expected {expected}");
            }
            bool equal = string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            if (x.Equals(y, StringComparison.OrdinalIgnoreCase) != equal || y.Equals(x, StringComparison.OrdinalIgnoreCase) != equal) throw new DiffException($"{Slice.Escape(a)} equals {Slice.Escape(b)}: expected {equal}");
        }
    }

    [Test]
    public async Task CompareWithIndicesMatchesString()
    {
        Gen.Select(Pairs, Inputs.Index, Inputs.Index, Inputs.Index).Sample(t =>
        {
            ((Slice a, Slice b), int ia, int ib, int len) = t;
            const StringComparison c = StringComparison.OrdinalIgnoreCase;
            if (!TestCultures.StringMisorders(c, a.Str, b.Str)) Diff.Same(() => Math.Sign(string.Compare(a.Str, ia, b.Str, ib, len, c)), () => Math.Sign(Stringlet.Compare(a.View, ia, b.View, ib, len, c)), () => $"Compare({a}, {ia}, {b}, {ib}, {len}, {c})");
        }, iter: Iter);
        await Task.CompletedTask;
    }

    private static readonly Gen<StringComparison> OrdinalComparison =
        Gen.OneOf(Gen.Const(StringComparison.Ordinal), Gen.Const(StringComparison.OrdinalIgnoreCase));

    /// <summary>An index around the edges of a view of length <paramref name="length"/> (-1, 0, Length - 1, Length, Length + 1), or random.</summary>
    private static Gen<int> EdgeIndex(int length) =>
        Gen.OneOf(Gen.Int[-1, 1], Gen.Int[length - 1, length + 1], Inputs.Index);

    private static Gen<(Slice s, string n, int a, int b, StringComparison c)> SearchCases =>
        Inputs.AsciiSlice.SelectMany(s => Gen.Select(Inputs.AsciiNeedleFor(s), EdgeIndex(s.Length), EdgeIndex(s.Length), OrdinalComparison)
            .Select(t => (s, t.Item1, t.Item2, t.Item3, t.Item4)));

    [Test]
    public async Task StartsWithEndsWithContainsMatchString()
    {
        SearchCases.Sample(t =>
        {
            (Slice s, string n, _, _, StringComparison c) = t;
            Diff.Same(() => s.Str.StartsWith(n, c), () => s.View.StartsWith(n, c), () => $"{s}.StartsWith({Slice.Escape(n)}, {c})");
            Diff.Same(() => s.Str.EndsWith(n, c), () => s.View.EndsWith(n, c), () => $"{s}.EndsWith({Slice.Escape(n)}, {c})");
            Diff.Same(() => s.Str.IndexOf(n, c) >= 0, () => s.View.Contains(n, c), () => $"{s}.Contains({Slice.Escape(n)}, {c})");
        }, iter: Iter);

        var line = new Stringlet("> Content-Type: text/html", 2, 23);
        await Assert.That(line.StartsWith("content-type:", StringComparison.OrdinalIgnoreCase)).IsTrue();
        await Assert.That(line.EndsWith("TEXT/HTML", StringComparison.OrdinalIgnoreCase)).IsTrue();
    }

    [Test]
    public async Task IndexOfMatchesString()
    {
        SearchCases.Sample(t =>
        {
            (Slice s, string n, int a, int b, StringComparison c) = t;
            char ch = n.Length > 0 ? n[0] : 'e';
            Diff.Same(() => s.Str.IndexOf(n, c), () => s.View.IndexOf(n, c), () => $"{s}.IndexOf({Slice.Escape(n)}, {c})");
            Diff.Same(() => s.Str.IndexOf(n, a, c), () => s.View.IndexOf(n, a, c), () => $"{s}.IndexOf({Slice.Escape(n)}, {a}, {c})");
            Diff.Same(() => s.Str.IndexOf(n, a, b, c), () => s.View.IndexOf(n, a, b, c), () => $"{s}.IndexOf({Slice.Escape(n)}, {a}, {b}, {c})");
            Diff.Same(() => s.Str.IndexOf(ch.ToString(), c), () => s.View.IndexOf(ch, c), () => $"{s}.IndexOf('{Slice.Escape(ch.ToString())}', {c})");
        }, iter: Iter);

        var log = new Stringlet("12:00 [error] disk full", 0, 23);
        await Assert.That(log.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase)).IsEqualTo(7);
        await Assert.That(log.IndexOf('E', StringComparison.OrdinalIgnoreCase)).IsEqualTo(7);
    }

    /// <summary>A match and a character outside ASCII at every place, in short text and around 128 characters, from where on text is checked for ASCII first.</summary>
    [Test]
    public void LastIndexOfMatchesStringWhereverTheMatchIs()
    {
        foreach (int length in new[] { 1, 2, 3, 4, 5, 8, 9, 13, 127, 128, 129, 130, 131, 134 })
        {
            int step = length > 100 ? 5 : 1;
            foreach (string sought in new[] { "k", "sK", "Skb" })
            {
                for (int at = -1; at < length; at += step)
                {
                    foreach (char other in "b\u00e9\u017f\u212a")
                    {
                        for (int otherAt = 0; otherAt < length; otherAt += step)
                        {
                            char[] chars = new string('b', length).ToCharArray();
                            for (int i = 0; at >= 0 && i < sought.Length && at + i < length; i++) chars[at + i] = (char)(sought[i] ^ 0x20);
                            chars[otherAt] = other;
                            string text = new(chars);
                            var view = new Stringlet(sought + text + sought, sought.Length, length);
                            int expected = text.LastIndexOf(sought, StringComparison.OrdinalIgnoreCase);
                            if (view.LastIndexOf(sought, StringComparison.OrdinalIgnoreCase) != expected) throw new DiffException($"{Slice.Escape(text)}: {sought}, expected {expected}");
                            if (other == 'b') break;
                        }
                    }
                }
            }
        }
    }

    [Test]
    public async Task LastIndexOfMatchesString()
    {
        SearchCases.Sample(t =>
        {
            (Slice s, string n, int a, int b, StringComparison c) = t;
            Diff.Same(() => s.Str.LastIndexOf(n, c), () => s.View.LastIndexOf(n, c), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {c})");
            Diff.Same(() => s.Str.LastIndexOf(n, a, c), () => s.View.LastIndexOf(n, a, c), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {a}, {c})");
            Diff.Same(() => s.Str.LastIndexOf(n, a, b, c), () => s.View.LastIndexOf(n, a, b, c), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {a}, {b}, {c})");
        }, iter: Iter);

        var name = new Stringlet("/tmp/archive.tar.gz", 5, 14);
        await Assert.That(name.LastIndexOf(".", StringComparison.Ordinal)).IsEqualTo(11);
        await Assert.That(name.LastIndexOf(".TAR", StringComparison.OrdinalIgnoreCase)).IsEqualTo(7);
    }

    [Test]
    public async Task LastIndexOfEdgeArgumentsMatchString()
    {
        string[] sources = { "", "a", "abcab", "xABcaBx" };
        string[] values = { "", "a", "AB", "b", "zz", "abcabc" };
        foreach (string text in sources)
        {
            var slice = new Slice("<" + text + ">", 1, text.Length);
            foreach (string n in values)
            {
                foreach (StringComparison c in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                {
                    for (int a = -2; a <= text.Length + 2; a++)
                    {
                        Diff.Same(() => slice.Str.LastIndexOf(n, a, c), () => slice.View.LastIndexOf(n, a, c), () => $"{slice}.LastIndexOf({Slice.Escape(n)}, {a}, {c})");
                        for (int b = -1; b <= text.Length + 2; b++)
                        {
                            Diff.Same(() => slice.Str.LastIndexOf(n, a, b, c), () => slice.View.LastIndexOf(n, a, b, c), () => $"{slice}.LastIndexOf({Slice.Escape(n)}, {a}, {b}, {c})");
                        }
                    }
                }
            }
        }
        await Task.CompletedTask;
    }

    [Test]
    public async Task NonAsciiTextKeepsTheRuntimesAnswer()
    {
        // Characters that fold to ASCII letters on some runtime: the answer must be this runtime's, whatever it is.
        string[] texts = { "\u0131", "I", "i", "\u017F", "S", "s", "\u212A", "K", "k", "\u00E9", "\u00C9", "x\u0131y", "XIY" };
        foreach (string x in texts)
        {
            foreach (string y in texts)
            {
                var a = new Slice("[" + x + "]", 1, x.Length);
                var b = new Slice("(" + y + ")", 1, y.Length);
                const StringComparison c = StringComparison.OrdinalIgnoreCase;
                Diff.Same(() => a.Str.Equals(b.Str, c), () => a.View.Equals(b.View, c), () => $"{a}.Equals({b})");
                if (!TestCultures.StringMisorders(c, a.Str, b.Str)) Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str, c)), () => Math.Sign(Stringlet.Compare(a.View, b.View, c)), () => $"Compare({a}, {b})");
                Diff.Same(() => a.Str.StartsWith(b.Str, c), () => a.View.StartsWith(b.View, c), () => $"{a}.StartsWith({b})");
                Diff.Same(() => a.Str.IndexOf(b.Str, c), () => a.View.IndexOf(b.View, c), () => $"{a}.IndexOf({b})");
                Diff.Same(() => a.Str.LastIndexOf(b.Str, c), () => a.View.LastIndexOf(b.View, c), () => $"{a}.LastIndexOf({b})");
            }
        }
        await Task.CompletedTask;
    }

    [Test]
    public async Task ReplaceMatchesString()
    {
#if NETCOREAPP // .NET Framework has no string.Replace(string, string, StringComparison) to compare with.
        SearchCases.Sample(t =>
        {
            (Slice s, string n, _, _, StringComparison c) = t;
            if (n.Length == 0) return;
            Diff.Same(() => s.Str.Replace(n, "#", c), () => s.View.Replace(n, "#", c), () => $"{s}.Replace({Slice.Escape(n)}, \"#\", {c})");
        }, iter: Iter);
#endif

        var view = new Stringlet("<abc>", 1, 3);
        Stringlet same = view.Replace("zzz", "y", StringComparison.OrdinalIgnoreCase);
        await Assert.That(ReferenceEquals(same.OriginalString, view.OriginalString) && same.Start == 1 && same.Length == 3).IsTrue();
    }
}
