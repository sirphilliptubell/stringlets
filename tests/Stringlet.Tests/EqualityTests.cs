using System.Collections.Generic;
using System.Globalization;

namespace Stringlets.Tests;

public class EqualityTests
{
    [Test]
    public async Task IgnoreCaseEqualityOfMixedTextMatchesString()
    {
        // Text of letters and of non-letters that differ from each other only in bit 0x20 ('@' and '`', '[' and '{'),
        // with one character changed (case, letter, or non-ASCII) at each position, against string's own answer.
        const string ascii = "aZq@`[{09 ";
        string[] swaps = { "", "\u00E9", "\u017F", "\u212A", "k", "K", "s", "@", "`" };
        var random = new Random(5);
        for (int length = 1; length <= 40; length++)
        {
            var chars = new char[length];
            for (int k = 0; k < length; k++) chars[k] = ascii[random.Next(ascii.Length)];
            string text = new string(chars);
            for (int at = 0; at < length; at++)
            {
                foreach (string swap in swaps)
                {
                    string other = swap.Length == 0
                        ? text.Substring(0, at) + (char)(text[at] ^ 0x20) + text.Substring(at + 1)
                        : text.Substring(0, at) + swap + text.Substring(at + 1);
                    var a = new Stringlet("<" + text + ">", 1, text.Length);
                    var b = new Stringlet("[" + other + "]", 1, other.Length);
                    await Assert.That(a.Equals(b, StringComparison.OrdinalIgnoreCase))
                        .IsEqualTo(string.Equals(text, other, StringComparison.OrdinalIgnoreCase)).Because(text + " / " + other);
                }
            }
        }
    }

    [Test]
    public async Task SameTextFromDifferentSources()
    {
        var a = new Stringlet("xxhello", 2, 5);
        var b = new Stringlet("hello!!", 0, 5);
        await Assert.That(a == b).IsTrue();
        await Assert.That(a.Equals(b)).IsTrue();
        await Assert.That(a != b).IsFalse();
        await Assert.That(a.Equals((object)b)).IsTrue();
        await Assert.That(a.Equals((object)"hello")).IsTrue();
        await Assert.That(a.Equals((object)42)).IsFalse();
        await Assert.That(Stringlet.Equals(a, b)).IsTrue();
    }

    [Test]
    public async Task ComparingWithStringLiteralAndNull()
    {
        Stringlet s = new Stringlet("say hello", 4, 5);
        await Assert.That(s == "hello").IsTrue();
        await Assert.That("hello" == s).IsTrue();
        await Assert.That(s != "hellO").IsTrue();
        await Assert.That(s == null).IsFalse();
        await Assert.That(null == s).IsFalse();
        string? nullString = null;
        await Assert.That(default(Stringlet) == nullString).IsTrue();
        await Assert.That(default(Stringlet) == "").IsFalse();
    }

    [Test]
    public async Task IgnoreCase()
    {
        Stringlet s = "hello";
        await Assert.That(s.Equals("HELLO", StringComparison.OrdinalIgnoreCase)).IsTrue();
        await Assert.That(Stringlet.Equals(s, "HELLO", StringComparison.OrdinalIgnoreCase)).IsTrue();
        await Assert.That(() => s.Equals("x", (StringComparison)99)).Throws<ArgumentException>();
        await Assert.That(() => default(Stringlet).Equals("x", (StringComparison)99)).Throws<ArgumentException>();
    }

    [Test]
    public async Task EqualsWithComparisonMatchesString()
    {
        Gen.Select(Inputs.Slice, Inputs.Text, Inputs.Comparison).Sample(t =>
        {
            (Slice s, string other, StringComparison c) = t;
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.Equals(other, c), () => s.View.Equals(other, c), () => $"{s}.Equals({Slice.Escape(other)}, {c})");
                Diff.Same(() => s.Str.Equals(s.Str, c), () => s.View.Equals(new Stringlet(s.Str), c), () => $"{s}.Equals(self, {c})");
            });
        }, iter: 1000);
        await Task.CompletedTask;
    }

    [Test]
    public async Task SliceHashEqualsStringHash()
    {
        var s = new Stringlet("xxhello", 2, 5);
        await Assert.That(s.GetHashCode()).IsEqualTo("hello".GetHashCode());
        await Assert.That(new Stringlet("hello").GetHashCode()).IsEqualTo("hello".GetHashCode());
    }

    [Test]
    public async Task HashParityProperty()
    {
        Inputs.Slice.Sample(s =>
        {
            if (s.View.GetHashCode() != s.Str.GetHashCode()) throw new DiffException($"hash mismatch for {s}");
            if (Stringlet.GetHashCode(s.Str.AsSpan()) != s.Str.GetHashCode()) throw new DiffException($"span hash mismatch for {s}");
        }, iter: 5000);
        // Long strings exercise vectorized and multi-block paths.
        var big = new string('q', 10_000) + "tail";
        await Assert.That(new Stringlet(big, 3, 9_000).GetHashCode()).IsEqualTo(big.Substring(3, 9_000).GetHashCode());
    }

#if NETFRAMEWORK
    [Test]
    public async Task NetFrameworkUsesVerifiedLegacyHash()
    {
        // The netstandard2.0 build must pick a non-allocating strategy on .NET Framework with default (non-randomized) hashing.
        await Assert.That(StringletHashing.SelectedStrategy.ToString()).IsEqualTo(Environment.Is64BitProcess ? "Legacy64" : "Legacy32");
        await Assert.That(StringletHashing.CanHashIgnoreCase).IsTrue();
    }
#endif

#if STRINGLET_NETSTANDARD
    [Test]
    public async Task NetStandardBuildOnModernRuntimeBindsSpanHash()
    {
        await Assert.That(StringletHashing.SelectedStrategy.ToString()).IsEqualTo("SpanApi");
    }
#endif

    /// <summary>
    /// The hash ignoring case, which .NET Framework computes in place, equals the runtime's for every UTF-16 character, every
    /// surrogate pair, and text of every length around its groups of four, with characters just outside the view.
    /// </summary>
    [Test]
    public void IgnoreCaseHashOfEveryCharacterMatchesStringComparer()
    {
        const StringComparison C = StringComparison.OrdinalIgnoreCase;
        var comparer = StringComparer.OrdinalIgnoreCase;
        void Check(string text)
        {
            var view = new Stringlet("e" + text + "\u0301", 1, text.Length);
            if (view.GetHashCode(C) != comparer.GetHashCode(text)) throw new DiffException($"hash ignoring case of {Slice.Escape(text)}");
        }
        for (int c = 0; c <= 0xFFFF; c++)
        {
            Check(((char)c).ToString());
            Check("ab" + (char)c + "cdefg");
        }
        for (int scalar = 0x10000; scalar <= 0x10FFFF; scalar += scalar < 0x20000 ? 1 : 61) Check("x" + char.ConvertFromUtf32(scalar) + "y");
        foreach (string pattern in new[] { "Words of text, ", "w\u00F6rds \u0130\u0131\u212A ", "\u03BB\u03CC\u03B3\u03BF\u03C2 ", "a\uD83D\uDE00 \uD801\uDC28 \uDC00\uD800", "ab\0cd{`@[" })
        {
            string all = string.Concat(Enumerable.Repeat(pattern, 10));
            for (int start = 0; start < pattern.Length; start++)
            {
                for (int length = 0; length <= 40; length++)
                {
                    string text = all.Substring(start, length);
                    Check(text);
                    if (new Stringlet(all, start, length).GetHashCode() != text.GetHashCode()) throw new DiffException($"hash of {Slice.Escape(text)}");
                }
            }
        }
    }

    [Test]
    public async Task HashWithComparisonIsConsistentWithEquality()
    {
        Gen.Select(Inputs.Slice, Inputs.Comparison.Where(c => c is StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase or StringComparison.InvariantCultureIgnoreCase)).Sample(t =>
        {
            (Slice s, StringComparison c) = t;
            Stringlet upper = s.View.ToUpperInvariant();
            if (s.View.Equals(upper, c) && s.View.GetHashCode(c) != upper.GetHashCode(c))
            {
                throw new DiffException($"equal under {c} but hashes differ: {s}");
            }
#if NET6_0_OR_GREATER
            if (s.View.GetHashCode(c) != s.Str.GetHashCode(c)) throw new DiffException($"hash({c}) mismatch with string for {s}");
#endif
        }, iter: 2000);
        await Task.CompletedTask;
    }

    [Test]
    public void CompareOrdinalFindsTheFirstDifferenceAnywhere() =>
        // Equal text up to 40 characters with one character changed (or a different length): differences at every
        // position of the four-at-a-time short path and past it, including characters above 0x7FFF.
        Gen.Select(Gen.String[Gen.Char["ab\u00E9\u7FFF\u8000\uFFFF"], 0, 40], Gen.Int[0, 40], Gen.Char["ab\u00E9\u7FFF\u8000\uFFFF"], Gen.Int[-2, 2]).Sample((text, at, c, lengthDelta) =>
        {
            string other = at < text.Length ? text.Substring(0, at) + c + text.Substring(at + 1) : text;
            if (lengthDelta < 0) other = other.Substring(0, Math.Max(0, other.Length + lengthDelta));
            else if (lengthDelta > 0) other += new string('a', lengthDelta);
            var x = new Stringlet("<" + text + ">", 1, text.Length);
            var y = new Stringlet("[" + other + "]", 1, other.Length);
            Diff.Same(() => Math.Sign(string.CompareOrdinal(text, other)), () => Math.Sign(Stringlet.CompareOrdinal(x, y)),
                      () => $"CompareOrdinal({Slice.Escape(text)}, {Slice.Escape(other)})");
        }, iter: 5000);

    /// <summary>
    /// Ordinal comparison, which .NET Framework runs on the pinned strings eight characters at a time up to 256 characters and
    /// with vectors past that: one difference at every position, and views that differ only in length or outside their range.
    /// Equality does the same up to 288.
    /// </summary>
    [Test]
    public void OrdinalComparisonFindsADifferenceAtEveryPosition()
    {
        foreach (int length in Enumerable.Range(0, 34).Concat([255, 256, 257, 258, 288, 289, 300]))
        {
            string text = string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + i % 26)));
            foreach (int extra in new[] { 0, 1, 9 })
            {
                for (int at = -1; at < length; at++)
                {
                    foreach (char c in at < 0 ? "a" : "A\uFFFF")
                    {
                        string other = (at < 0 ? text : text.Substring(0, at) + c + text.Substring(at + 1)) + new string('z', extra);
                        var x = new Stringlet("<" + text + ">", 1, text.Length);
                        var y = new Stringlet("[[" + other + "]", 2, other.Length);
                        int expected = Math.Sign(string.CompareOrdinal(text, other));
                        int[] actual =
                        [
                            Math.Sign(Stringlet.CompareOrdinal(x, y)), -Math.Sign(Stringlet.CompareOrdinal(y, x)),
                            Math.Sign(Stringlet.Compare(x, y, StringComparison.Ordinal)), -Math.Sign(Stringlet.Compare(y, x, StringComparison.Ordinal)),
                        ];
                        if (actual.Any(sign => sign != expected))
                            throw new DiffException($"length {length} + {extra}, difference at {at}: expected {expected}, got {string.Join(", ", actual)}");
                        bool[] equal = [x.Equals(y), y.Equals(x), x == other, text == y, x.Equals(y, StringComparison.Ordinal)];
                        if (equal.Any(e => e != (expected == 0)))
                            throw new DiffException($"length {length} + {extra}, difference at {at}: got equality {string.Join(", ", equal)}");
                    }
                }
            }
        }
    }

    [Test]
    public async Task CompareMatchesString()
    {
        Gen.Select(Inputs.Slice, Inputs.Slice, Inputs.Comparison).Sample(t =>
        {
            (Slice a, Slice b, StringComparison c) = t;
            Diff.InCultures(() =>
            {
                if (!TestCultures.StringMisorders(c, a.Str, b.Str)) Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str, c)), () => Math.Sign(Stringlet.Compare(a.View, b.View, c)), () => $"Compare({a}, {b}, {c})");
                Diff.Same(() => Math.Sign(a.Str.CompareTo(b.Str)), () => Math.Sign(a.View.CompareTo(b.View)), () => $"{a}.CompareTo({b})");
                Diff.Same(() => Math.Sign(a.Str.CompareTo((object)b.Str)), () => Math.Sign(a.View.CompareTo((object)b.View)), () => $"{a}.CompareTo(object {b})");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str)), () => Math.Sign(Stringlet.Compare(a.View, b.View)), () => $"Compare({a}, {b})");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str, true)), () => Math.Sign(Stringlet.Compare(a.View, b.View, true)), () => $"Compare({a}, {b}, true)");
                Diff.Same(() => Math.Sign(string.CompareOrdinal(a.Str, b.Str)), () => Math.Sign(Stringlet.CompareOrdinal(a.View, b.View)), () => $"CompareOrdinal({a}, {b})");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str, CultureInfo.InvariantCulture, CompareOptions.IgnoreSymbols)),
                          () => Math.Sign(Stringlet.Compare(a.View, b.View, CultureInfo.InvariantCulture, CompareOptions.IgnoreSymbols)), () => $"Compare({a}, {b}, Invariant, IgnoreSymbols)");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, b.Str, true, CultureInfo.InvariantCulture)),
                          () => Math.Sign(Stringlet.Compare(a.View, b.View, true, CultureInfo.InvariantCulture)), () => $"Compare({a}, {b}, true, Invariant)");
            });
        }, iter: 1000);
        await Task.CompletedTask;
    }

    /// <summary>
    /// Text just outside a view never takes part in a comparison, even where a culture would join it to the last character:
    /// combining marks, the second half of a surrogate pair, letters that sort as one (Hungarian "dzs"), ignorable characters.
    /// </summary>
    [Test]
    public void CompareIgnoresTextOutsideTheView()
    {
        string[] texts = ["", "e", "E", "\u00E9", "ad", "adz", "az", "co-op", "coop", "\uD83D", "a\0b", "\u00AD", "stra\u00DFe", "STRASSE"];
        string[] outside = ["\u0301", "\uDE00", "z", "zs", "\0", "\u200D", "\u00AD"];
        foreach (string culture in new[] { "", "en-US", "hu-HU", "tr-TR" })
        {
            var info = TestCultures.Get(culture);
            foreach (string a in texts)
            {
                foreach (string b in texts)
                {
                    foreach (string extra in outside)
                    {
                        var x = new Stringlet(extra + a + extra, extra.Length, a.Length);
                        var y = new Stringlet(b + extra, 0, b.Length);
                        foreach (CompareOptions options in new[] { CompareOptions.None, CompareOptions.IgnoreCase, CompareOptions.IgnoreNonSpace, CompareOptions.Ordinal, CompareOptions.OrdinalIgnoreCase })
                        {
                            int expected = Math.Sign(string.Compare(a, b, info, options)), actual = Math.Sign(Stringlet.Compare(x, y, info, options));
                            if (actual != expected) throw new DiffException($"Compare({Slice.Escape(a)}, {Slice.Escape(b)}, {culture}, {options}) next to {Slice.Escape(extra)}: {actual}, not {expected}");
                        }
                    }
                }
            }
        }
    }

    [Test]
    public async Task CompareWithIndicesMatchesString()
    {
        Gen.Select(Inputs.Slice, Inputs.Slice, Inputs.Index, Inputs.Index, Inputs.Index, Inputs.Comparison).Sample(t =>
        {
            (Slice a, Slice b, int ia, int ib, int len, StringComparison c) = t;
            Diff.InCultures(() =>
            {
                if (!TestCultures.StringMisorders(c, a.Str, b.Str)) Diff.Same(() => Math.Sign(string.Compare(a.Str, ia, b.Str, ib, len, c)), () => Math.Sign(Stringlet.Compare(a.View, ia, b.View, ib, len, c)), () => $"Compare({a}, {ia}, {b}, {ib}, {len}, {c})");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, ia, b.Str, ib, len)), () => Math.Sign(Stringlet.Compare(a.View, ia, b.View, ib, len)), () => $"Compare({a}, {ia}, {b}, {ib}, {len})");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, ia, b.Str, ib, len, true)), () => Math.Sign(Stringlet.Compare(a.View, ia, b.View, ib, len, true)), () => $"Compare({a}, {ia}, {b}, {ib}, {len}, true)");
                Diff.Same(() => Math.Sign(string.Compare(a.Str, ia, b.Str, ib, len, CultureInfo.InvariantCulture, CompareOptions.None)),
                          () => Math.Sign(Stringlet.Compare(a.View, ia, b.View, ib, len, CultureInfo.InvariantCulture, CompareOptions.None)), () => $"Compare({a}, {ia}, {b}, {ib}, {len}, Invariant)");
                Diff.Same(() => Math.Sign(string.CompareOrdinal(a.Str, ia, b.Str, ib, len)), () => Math.Sign(Stringlet.CompareOrdinal(a.View, ia, b.View, ib, len)), () => $"CompareOrdinal({a}, {ia}, {b}, {ib}, {len})");
            });
        }, iter: 1500);
        await Task.CompletedTask;
    }

    [Test]
    public async Task NullOrdering()
    {
        await Assert.That(Stringlet.Compare(default, "a")).IsLessThan(0);
        await Assert.That(Stringlet.Compare("a", default)).IsGreaterThan(0);
        await Assert.That(Stringlet.Compare(default, default)).IsEqualTo(0);
        await Assert.That(((Stringlet)"a").CompareTo((object?)null)).IsEqualTo(1);
        await Assert.That(() => ((Stringlet)"a").CompareTo((object)42)).Throws<ArgumentException>();
    }

    [Test]
    public async Task CaseInsensitiveDictionary()
    {
        var dict = new Dictionary<Stringlet, int>(StringletComparer.OrdinalIgnoreCase) { [new Stringlet("say Hello", 4, 5)] = 1 };
        await Assert.That(dict.ContainsKey("HELLO")).IsTrue();
        await Assert.That(dict["hello"]).IsEqualTo(1);
    }

    [Test]
    public async Task ComparerMatchesStringComparer()
    {
        var pairs = new (StringletComparer, Func<StringComparer>)[]
        {
            (StringletComparer.Ordinal, () => StringComparer.Ordinal),
            (StringletComparer.OrdinalIgnoreCase, () => StringComparer.OrdinalIgnoreCase),
            (StringletComparer.InvariantCulture, () => StringComparer.InvariantCulture),
            (StringletComparer.InvariantCultureIgnoreCase, () => StringComparer.InvariantCultureIgnoreCase),
        };
        Gen.Select(Inputs.Slice, Inputs.Slice).Sample(t =>
        {
            (Slice a, Slice b) = t;
            foreach ((StringletComparer mine, Func<StringComparer> theirs) in pairs)
            {
                if (!TestCultures.StringMisorders(ReferenceEquals(mine, StringletComparer.OrdinalIgnoreCase) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal, a.Str, b.Str)) Diff.Same(() => Math.Sign(theirs().Compare(a.Str, b.Str)), () => Math.Sign(mine.Compare(a.View, b.View)), () => $"Compare {a} {b}");
                Diff.Same(() => theirs().Equals(a.Str, b.Str), () => mine.Equals(a.View, b.View), () => $"Equals {a} {b}");
                Diff.Same(() => theirs().GetHashCode(a.Str), () => mine.GetHashCode(a.View), () => $"GetHashCode {a}");
            }
            Diff.InCultures(() =>
            {
                Diff.Same(() => Math.Sign(StringComparer.CurrentCulture.Compare(a.Str, b.Str)), () => Math.Sign(StringletComparer.CurrentCulture.Compare(a.View, b.View)), () => $"CurrentCulture {a} {b}");
                Diff.Same(() => StringComparer.CurrentCultureIgnoreCase.Equals(a.Str, b.Str), () => StringletComparer.CurrentCultureIgnoreCase.Equals(a.View, b.View), () => $"CurrentCultureIgnoreCase {a} {b}");
            });
        }, iter: 1000);
        await Assert.That(StringletComparer.FromComparison(StringComparison.OrdinalIgnoreCase)).IsSameReferenceAs(StringletComparer.OrdinalIgnoreCase);
        await Assert.That(StringletComparer.Create(CultureInfo.InvariantCulture, ignoreCase: true).Equals("a", "A")).IsTrue();
        await Assert.That(StringletComparer.Ordinal.Equals((object)"ab", (object)new Stringlet("xab", 1, 2))).IsTrue();
    }

#if NET9_0_OR_GREATER && !STRINGLET_NETSTANDARD
    [Test]
    public async Task AlternateLookupWithStringKey()
    {
        var dict = new Dictionary<Stringlet, int>(StringletComparer.Ordinal) { [new Stringlet("xx apple yy", 3, 5)] = 7 };
        Dictionary<Stringlet, int>.AlternateLookup<string> byString = dict.GetAlternateLookup<string>();
        await Assert.That(byString.TryGetValue("apple", out int v)).IsTrue();
        await Assert.That(v).IsEqualTo(7);
        await Assert.That(byString.ContainsKey("Apple")).IsFalse();

        var ci = new Dictionary<Stringlet, int>(StringletComparer.OrdinalIgnoreCase) { ["Apple"] = 1 };
        await Assert.That(ci.GetAlternateLookup<string>().ContainsKey("APPLE")).IsTrue();
        await Assert.That(ci.GetAlternateLookup<ReadOnlySpan<char>>().ContainsKey("aPPle".AsSpan())).IsTrue();

        var culture = new Dictionary<Stringlet, int>(StringletComparer.InvariantCultureIgnoreCase) { ["Apple"] = 1 };
        await Assert.That(culture.GetAlternateLookup<string>().ContainsKey("APPLE")).IsTrue();
    }
#endif

    /// <summary>
    /// .NET Framework compares four characters at a time, ignoring case by bit arithmetic: every pair of characters at the
    /// edges of the letter ranges and of ASCII, at every position of texts around that size, also when one is a prefix.
    /// </summary>
    [Test]
    public void IgnoreCaseOrderOfEveryPairMatchesString()
    {
        const string edges = "\0/09:@AMZ[_`amz{~\u007F\u0080\u00C9\u00E9\uFFFF";
        foreach (char x in edges)
        {
            foreach (char y in edges)
            {
                for (int before = 0; before <= 8; before++)
                {
                    foreach (string after in new[] { "", "b", "bcdef" })
                    {
                        string a = "aBcDeFgH".Substring(0, before) + x + after, b = "AbCdEfGh".Substring(0, before) + y + after.ToUpperInvariant();
                        foreach (string other in new[] { b, b + "x", b.Substring(0, before) })
                        {
                            int expected = Math.Sign(string.Compare(a, other, StringComparison.OrdinalIgnoreCase));
                            int actual = Math.Sign(Stringlet.Compare(new Stringlet("<" + a + ">", 1, a.Length), new Stringlet("{" + other + "}", 1, other.Length), StringComparison.OrdinalIgnoreCase));
                            if (actual != expected) throw new InvalidOperationException($"{Slice.Escape(a)} and {Slice.Escape(other)}: {actual}, string {expected}");
                        }
                    }
                }
            }
        }
    }
}
