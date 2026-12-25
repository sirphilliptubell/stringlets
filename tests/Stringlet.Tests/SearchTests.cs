using System.Globalization;

namespace Stringlets.Tests;

public class SearchTests
{
    private const int Iter = 800;

    private static Gen<(Slice s, string needle, int a, int b, StringComparison c)> Cases =>
        Inputs.Slice.SelectMany(s => Gen.Select(Inputs.NeedleFor(s), Inputs.Index, Inputs.Index, Inputs.Comparison)
            .Select(t => (s, t.Item1, t.Item2, t.Item3, t.Item4)));

    /// <summary>
    /// Searches for characters, over the whole view and over ranges, on both sides of the lengths and numbers of characters at
    /// which .NET Framework changes its method, with a match at each position and just outside the range.
    /// </summary>
    [Test]
    public void CharacterSearchesOfEveryLengthMatchString()
    {
        foreach (int length in new[] { 0, 1, 2, 7, 8, 9, 15, 16, 17, 31, 32, 33, 39, 40, 41, 63, 64, 65, 66, 67, 68, 70 })
        {
            foreach (int characters in new[] { 0, 1, 2, 3, 4, 5, 6, 12 })
            {
                char[] any = ",;:!?.+-*/=(".Substring(0, characters).ToCharArray();
                char value = characters == 0 ? ',' : any[characters - 1];
                for (int at = -1; at < length; at += length > 20 && at > 2 && at < length - 4 ? 5 : 1)
                {
                    char[] chars = new string('a', length).ToCharArray();
                    if (at >= 0) chars[at] = value;
                    string inside = new(chars), text = "ab" + inside + "cd";
                    var whole = new Stringlet(value + inside + value, 1, length);
                    var view = new Stringlet(value + text + value, 1, text.Length);
                    bool same = whole.IndexOf(value) == inside.IndexOf(value) && whole.LastIndexOf(value) == inside.LastIndexOf(value)
                        && whole.IndexOfAny(any) == inside.IndexOfAny(any) && whole.LastIndexOfAny(any) == inside.LastIndexOfAny(any)
                        && view.IndexOf(value, 2, length) == text.IndexOf(value, 2, length) && view.LastIndexOf(value, length + 1, length) == text.LastIndexOf(value, length + 1, length)
                        && view.IndexOfAny(any, 2, length) == text.IndexOfAny(any, 2, length) && view.LastIndexOfAny(any, length + 1, length) == text.LastIndexOfAny(any, length + 1, length);
                    if (!same) throw new DiffException($"{characters} characters in {length}, found at {at}");
                }
            }
        }
    }

    /// <summary>
    /// Searches for one to three characters among several matches and characters that differ from them in one bit, which the
    /// .NET Framework build, reading four characters at once, must tell apart.
    /// </summary>
    [Test]
    public void CharacterSearchesAmongLookalikesMatchString()
    {
        var random = new Random(17);
        const string lookalikes = "-\u002E\u003B\u802C\u012C\uFFFF\0a", matches = ",;\u8001";
        for (int round = 0; round < 20000; round++)
        {
            var chars = new char[random.Next(200)];
            int rare = random.Next(3) switch { 0 => 4, 1 => 60, _ => 1000 };
            for (int i = 0; i < chars.Length; i++) chars[i] = random.Next(rare) == 0 ? matches[random.Next(3)] : lookalikes[random.Next(lookalikes.Length)];
            string text = new(chars);
            char[] any = matches.Substring(random.Next(3)).ToCharArray();
            var view = new Stringlet(matches + text + matches, 3, text.Length);
            bool same = view.IndexOfAny(any) == text.IndexOfAny(any) && view.LastIndexOfAny(any) == text.LastIndexOfAny(any)
                && view.IndexOf(any[0]) == text.IndexOf(any[0]) && view.LastIndexOf(any[0]) == text.LastIndexOf(any[0]);
            if (!same) throw new DiffException($"{any.Length} characters from {Slice.Escape(any[0].ToString())} in {Slice.Escape(text)}");
        }
    }

    /// <summary>
    /// Searches by culture, and ignoring case outside ASCII, over ranges of a longer string: text just outside the view never
    /// takes part, even where a culture would join it to the first or last character.
    /// </summary>
    [Test]
    public void SearchesIgnoreTextOutsideTheView()
    {
        string[] texts = ["e", "ee", "xe", "ex", "\u00E9", "dz", "adza", "a\u00ADb", "\uD83D", "a\0b", "stra\u00DFe", "o\u0308o", "I\u0131i\u0130", "\u212Ak"];
        string[] values = ["e", "E", "\u00E9", "d", "dz", "z", "\u00AD", "\uD83D", "ab", "\0", "ss", "\u00DF", "\u0308", "o", "i", "K", "\u212A", "missing"];
        string[] outside = ["\u0301", "\uDE00", "z", "s", "\0", "\u200D", "\u00AD", "e"];
        StringComparison[] comparisons = [StringComparison.CurrentCulture, StringComparison.CurrentCultureIgnoreCase, StringComparison.InvariantCulture, StringComparison.InvariantCultureIgnoreCase, StringComparison.OrdinalIgnoreCase];
        foreach (string text in texts)
        {
            foreach (string value in values)
            {
                foreach (string extra in outside)
                {
                    var view = new Stringlet(extra + text + extra, extra.Length, text.Length);
                    var sought = new Stringlet(extra + value + extra, extra.Length, value.Length);
                    Diff.InCultures(() =>
                    {
                        foreach (StringComparison c in comparisons)
                        {
                            Diff.Same(() => text.IndexOf(value, c), () => view.IndexOf(sought, c), () => $"{Slice.Escape(text)}.IndexOf({Slice.Escape(value)}, {c}) next to {Slice.Escape(extra)}");
                            Diff.Same(() => text.LastIndexOf(value, c), () => view.LastIndexOf(sought, c), () => $"{Slice.Escape(text)}.LastIndexOf({Slice.Escape(value)}, {c}) next to {Slice.Escape(extra)}");
                            Diff.Same(() => text.IndexOf(value, text.Length - 1, 1, c), () => view.IndexOf(sought, text.Length - 1, 1, c), () => $"{Slice.Escape(text)}.IndexOf({Slice.Escape(value)}, last, 1, {c}) next to {Slice.Escape(extra)}");
                        }
                        Diff.Same(() => text.LastIndexOf(value), () => view.LastIndexOf(sought), () => $"{Slice.Escape(text)}.LastIndexOf({Slice.Escape(value)}) next to {Slice.Escape(extra)}");
                    });
                }
            }
        }
    }

    /// <summary>
    /// IndexOf ignoring case, which .NET Framework runs on the pinned string: matches at every position around its groups of
    /// four and its limit of 128 positions, false starts, and a character outside ASCII before, in and after the match.
    /// </summary>
    [Test]
    public void IndexOfIgnoringCaseAtEveryPositionMatchesString()
    {
        const StringComparison C = StringComparison.OrdinalIgnoreCase;
        foreach (string value in new[] { "k", "#", "Key", "[end", "KkKkKk" })
        {
            foreach (int length in Enumerable.Range(0, 22).Concat([126, 127, 128, 129, 130, 131, 132, 133, 134, 150, 300]))
            {
                foreach (int at in Enumerable.Range(-1, 22).Concat([120, 127, 128, 129, 140, 290]))
                {
                    if (at > length - value.Length || (at < 0 && at != -1)) continue;
                    foreach (string fill in new[] { "x", "k", "K{" })
                    {
                        char[] chars = string.Concat(Enumerable.Repeat(fill, length)).Substring(0, length).ToCharArray();
                        if (at >= 0) value.ToUpperInvariant().CopyTo(0, chars, at, value.Length);
                        foreach (int accent in new[] { -1, 0, at - 1, at, at + value.Length - 1, at + value.Length, length - 1 })
                        {
                            char[] changed = (char[])chars.Clone();
                            if (accent >= 0 && accent < length) changed[accent] = '\u212A'; // the Kelvin sign, which some runtimes fold to k
                            string text = new(changed);
                            var view = new Stringlet(value + text + value, value.Length, length);
                            int expected = text.IndexOf(value, C), actual = view.IndexOf(new Stringlet("<" + value + ">", 1, value.Length), C);
                            if (actual != expected) throw new DiffException($"{Slice.Escape(text)}.IndexOf({value}, OrdinalIgnoreCase): {actual}, not {expected}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Ordinal searches for text, which .NET Framework runs on the pinned string: matches around its groups of four, its scan of
    /// 128 positions and the 256 left at which it changes to another search, among false starts that are close together, far
    /// apart or missing. The view is followed by the text it is searched for.
    /// </summary>
    [Test]
    public void OrdinalIndexOfAtEveryPositionMatchesString()
    {
        const StringComparison C = StringComparison.Ordinal;
        foreach (string value in new[] { "", "a", "ab", "a--b", "a-----b" })
        {
            foreach (int gap in new[] { 1, 2, 5, 33, 63, 64, 65, 1000 }) // between false starts
            {
                foreach (int length in Enumerable.Range(0, 14).Concat([127, 128, 129, 130, 131, 132, 133, 255, 256, 257, 384, 390, 400, 700]))
                {
                    foreach (int at in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 126, 127, 128, 129, 200, 382, 390, 600, length - value.Length }.Distinct())
                    {
                        if (at > length - value.Length || at < -1) continue;
                        var chars = new char[length];
                        for (int i = 0; i < length; i++) chars[i] = i % gap == gap - 1 ? 'a' : 'x';
                        if (at >= 0) value.CopyTo(0, chars, at, value.Length);
                        string text = new(chars);
                        var view = new Stringlet(value + text + value, value.Length, length);
                        var sought = new Stringlet("<" + value + ">", 1, value.Length);
                        int from = Math.Min(3, length), count = Math.Max(0, length - from - 1);
                        int expected = text.IndexOf(value, C), actual = view.IndexOf(sought, C);
                        int expectedPart = text.IndexOf(value, from, count, C), actualPart = view.IndexOf(sought, from, count, C);
                        if (actual != expected || actualPart != expectedPart || view.Contains(sought) != text.Contains(value))
                        {
                            throw new DiffException($"{Slice.Escape(text)}, {Slice.Escape(value)}: {actual}, not {expected}; from {from}: {actualPart}, not {expectedPart}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// StartsWith and EndsWith, which .NET Framework runs on the pinned strings: affixes of every length around the limits, with
    /// the first or the last character changed, in ASCII and other text, and an affix one longer than the view.
    /// </summary>
    [Test]
    public void AffixesOfEveryLengthMatchString()
    {
        foreach (string pattern in new[] { "Words of text, ", "w\u00F6rds \u0130\u0131\u212A " })
        {
            string all = string.Concat(Enumerable.Repeat(pattern, 40));
            foreach (int length in Enumerable.Range(0, 20).Concat([31, 32, 33, 288, 289, 290]))
            {
                string text = all.Substring(1, length);
                var view = new Stringlet(all, 1, length);
                foreach (int size in new[] { 0, 1, length / 2, length - 1, length, length + 1 }.Where(n => n >= 0).Distinct())
                {
                    foreach (string affix in new[] { all.Substring(1, size), all.Substring(1 + Math.Max(0, length - size), size) })
                    {
                        string[] variants = size == 0 ? [affix] : [affix, affix.ToUpperInvariant(), "#" + affix.Substring(1), affix.Substring(0, size - 1) + "#"];
                        foreach (string value in variants)
                        {
                            var part = new Stringlet("<" + value + ">", 1, value.Length);
                            foreach (StringComparison c in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                            {
                                Diff.Same(() => text.StartsWith(value, c), () => view.StartsWith(part, c), () => $"\"{text}\".StartsWith(\"{value}\", {c})");
                                Diff.Same(() => text.EndsWith(value, c), () => view.EndsWith(part, c), () => $"\"{text}\".EndsWith(\"{value}\", {c})");
                            }
                        }
                    }
                }
            }
        }
    }

    [Test]
    public async Task ContainsStartsWithEndsWith()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, _, _, StringComparison c) = t;
            char ch = n.Length > 0 ? n[0] : 'a';
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.Contains(n), () => s.View.Contains(n), () => $"{s}.Contains({Slice.Escape(n)})");
                Diff.Same(() => s.Str.IndexOf(n, c) >= 0, () => s.View.Contains(n, c), () => $"{s}.Contains({Slice.Escape(n)}, {c})");
                Diff.Same(() => s.Str.IndexOf(ch) >= 0, () => s.View.Contains(ch), () => $"{s}.Contains('{ch}')");
                Diff.Same(() => s.Str.StartsWith(n), () => s.View.StartsWith(n), () => $"{s}.StartsWith({Slice.Escape(n)})");
                Diff.Same(() => s.Str.StartsWith(n, c), () => s.View.StartsWith(n, c), () => $"{s}.StartsWith({Slice.Escape(n)}, {c})");
                Diff.Same(() => s.Str.StartsWith(n, true, CultureInfo.InvariantCulture), () => s.View.StartsWith(n, true, CultureInfo.InvariantCulture), () => $"{s}.StartsWith({Slice.Escape(n)}, true, Invariant)");
                Diff.Same(() => s.Str.EndsWith(n), () => s.View.EndsWith(n), () => $"{s}.EndsWith({Slice.Escape(n)})");
                Diff.Same(() => s.Str.EndsWith(n, c), () => s.View.EndsWith(n, c), () => $"{s}.EndsWith({Slice.Escape(n)}, {c})");
                Diff.Same(() => s.Str.EndsWith(n, false, null), () => s.View.EndsWith(n, false, null), () => $"{s}.EndsWith({Slice.Escape(n)}, false, null)");
                Diff.Same(() => s.Str.Length > 0 && s.Str[0] == ch, () => s.View.StartsWith(ch), () => $"{s}.StartsWith('{ch}')");
                Diff.Same(() => s.Str.Length > 0 && s.Str[s.Str.Length - 1] == ch, () => s.View.EndsWith(ch), () => $"{s}.EndsWith('{ch}')");
            });
        }, iter: Iter);
        await Assert.That(() => ((Stringlet)"a").StartsWith((string)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => ((Stringlet)"a").StartsWith("a", (StringComparison)42)).Throws<ArgumentException>();
#if NET6_0_OR_GREATER
        Cases.Sample(t =>
        {
            (Slice s, string n, _, _, StringComparison c) = t;
            char ch = n.Length > 0 ? n[0] : 'a';
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.Contains(n, c), () => s.View.Contains(n, c), () => $"{s}.Contains({Slice.Escape(n)}, {c})");
                Diff.Same(() => s.Str.Contains(ch), () => s.View.Contains(ch), () => $"{s}.Contains('{ch}')");
                Diff.Same(() => s.Str.Contains(ch, c), () => s.View.Contains(ch, c), () => $"{s}.Contains('{ch}', {c})");
                Diff.Same(() => s.Str.StartsWith(ch), () => s.View.StartsWith(ch), () => $"{s}.StartsWith('{ch}')");
            });
        }, iter: Iter);
#endif
    }

    [Test]
    public async Task IndexOfChar()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, int a, int b, StringComparison c) = t;
            char ch = n.Length > 0 ? n[0] : 'x';
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.IndexOf(ch), () => s.View.IndexOf(ch), () => $"{s}.IndexOf('{ch}')");
                Diff.Same(() => s.Str.IndexOf(ch, a), () => s.View.IndexOf(ch, a), () => $"{s}.IndexOf('{ch}', {a})");
                Diff.Same(() => s.Str.IndexOf(ch, a, b), () => s.View.IndexOf(ch, a, b), () => $"{s}.IndexOf('{ch}', {a}, {b})");
                Diff.Same(() => s.Str.LastIndexOf(ch), () => s.View.LastIndexOf(ch), () => $"{s}.LastIndexOf('{ch}')");
                Diff.Same(() => s.Str.LastIndexOf(ch, a), () => s.View.LastIndexOf(ch, a), () => $"{s}.LastIndexOf('{ch}', {a})");
                Diff.Same(() => s.Str.LastIndexOf(ch, a, b), () => s.View.LastIndexOf(ch, a, b), () => $"{s}.LastIndexOf('{ch}', {a}, {b})");
#if NET6_0_OR_GREATER
                Diff.Same(() => s.Str.IndexOf(ch, c), () => s.View.IndexOf(ch, c), () => $"{s}.IndexOf('{ch}', {c})");
#endif
            });
        }, iter: Iter);
        await Task.CompletedTask;
    }

    [Test]
    public async Task IndexOfAny()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, int a, int b, _) = t;
            char[] any = n.ToCharArray();
            Diff.Same(() => s.Str.IndexOfAny(any), () => s.View.IndexOfAny(any), () => $"{s}.IndexOfAny({Slice.Escape(n)})");
            Diff.Same(() => s.Str.IndexOfAny(any, a), () => s.View.IndexOfAny(any, a), () => $"{s}.IndexOfAny({Slice.Escape(n)}, {a})");
            Diff.Same(() => s.Str.IndexOfAny(any, a, b), () => s.View.IndexOfAny(any, a, b), () => $"{s}.IndexOfAny({Slice.Escape(n)}, {a}, {b})");
            Diff.Same(() => s.Str.LastIndexOfAny(any), () => s.View.LastIndexOfAny(any), () => $"{s}.LastIndexOfAny({Slice.Escape(n)})");
            Diff.Same(() => s.Str.LastIndexOfAny(any, a), () => s.View.LastIndexOfAny(any, a), () => $"{s}.LastIndexOfAny({Slice.Escape(n)}, {a})");
            Diff.Same(() => s.Str.LastIndexOfAny(any, a, b), () => s.View.LastIndexOfAny(any, a, b), () => $"{s}.LastIndexOfAny({Slice.Escape(n)}, {a}, {b})");
        }, iter: Iter);
        await Assert.That(() => ((Stringlet)"a").IndexOfAny(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task IndexOfString()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, int a, int b, StringComparison c) = t;
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.IndexOf(n), () => s.View.IndexOf(n), () => $"{s}.IndexOf({Slice.Escape(n)})");
                Diff.Same(() => s.Str.IndexOf(n, a), () => s.View.IndexOf(n, a), () => $"{s}.IndexOf({Slice.Escape(n)}, {a})");
                Diff.Same(() => s.Str.IndexOf(n, a, b), () => s.View.IndexOf(n, a, b), () => $"{s}.IndexOf({Slice.Escape(n)}, {a}, {b})");
                Diff.Same(() => s.Str.IndexOf(n, c), () => s.View.IndexOf(n, c), () => $"{s}.IndexOf({Slice.Escape(n)}, {c})");
                Diff.Same(() => s.Str.IndexOf(n, a, c), () => s.View.IndexOf(n, a, c), () => $"{s}.IndexOf({Slice.Escape(n)}, {a}, {c})");
                Diff.Same(() => s.Str.IndexOf(n, a, b, c), () => s.View.IndexOf(n, a, b, c), () => $"{s}.IndexOf({Slice.Escape(n)}, {a}, {b}, {c})");
            });
        }, iter: Iter);
        await Assert.That(() => ((Stringlet)"a").IndexOf((string)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => ((Stringlet)"a").IndexOf((string)null!, (StringComparison)42)).Throws<ArgumentNullException>();
        await Assert.That(() => ((Stringlet)"a").IndexOf("a", (StringComparison)42)).Throws<ArgumentException>();
    }

    /// <summary>
    /// The searches ignoring case, over few letters, so that a value's first character stands almost everywhere, now and
    /// then, or nowhere; with characters that some other casing rule equates with ASCII letters.
    /// </summary>
    [Test]
    public void SearchIgnoringCaseAmongLookalikesMatchesString()
    {
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        var random = new Random(17);
        foreach (string letters in new[] { "aA", "aAbB", "kKsSiI\u212A\u017F\u0130\u0131", "axyzwXYZW%.,0123", "\u00E9\u00C9\u03B1\u0391a", "\u00E9\u00C9#", "a\uD801\uDC28\uDC00" })
        {
            for (int round = 0; round < 4000; round++)
            {
                string Next(int length) => new(Enumerable.Range(0, length).Select(_ => letters[random.Next(letters.Length)]).ToArray());
                string text = Next(random.Next(90)), value = Next(random.Next(5));
                if (round % 3 == 0 && text.Length > 6) value = text.Substring(random.Next(text.Length - 5), 1 + random.Next(4)).ToUpperInvariant();
                var view = new Stringlet("a" + text + "a", 1, text.Length);
                Diff.Same(() => text.LastIndexOf(value, ignoreCase), () => view.LastIndexOf(value, ignoreCase), () => $"{Slice.Escape(text)}.LastIndexOf({Slice.Escape(value)})");
                Diff.Same(() => text.IndexOf(value, ignoreCase), () => view.IndexOf(value, ignoreCase), () => $"{Slice.Escape(text)}.IndexOf({Slice.Escape(value)})");
                if (text.Length == 0) continue;
                int start = random.Next(text.Length), count = random.Next(start + 2);
                Diff.Same(() => text.LastIndexOf(value, start, count, ignoreCase), () => view.LastIndexOf(value, start, count, ignoreCase), () => $"{Slice.Escape(text)}.LastIndexOf({Slice.Escape(value)}, {start}, {count})");
                Diff.Same(() => text.IndexOf(value, start, text.Length - start, ignoreCase), () => view.IndexOf(value, start, text.Length - start, ignoreCase), () => $"{Slice.Escape(text)}.IndexOf({Slice.Escape(value)}, {start})");
            }
        }
    }

    /// <summary>Characters that other comparisons take for an ASCII letter stay as they are.</summary>
    [Test]
    public void ReplaceIgnoringCaseAmongLookalikesMatchesString()
    {
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        const string letters = "kKsSiI,\u212A\u017F\u0130\u0131\u00E9";
        var random = new Random(23);
        for (int round = 0; round < 3000; round++)
        {
            string text = new(Enumerable.Range(0, random.Next(40)).Select(_ => letters[random.Next(letters.Length)]).ToArray());
            string old = letters[random.Next(letters.Length)].ToString(), with = random.Next(3) switch { 0 => "", 1 => "x", _ => "--" };
#if NET
            string expected = text.Replace(old, with, ignoreCase);
#else
            string expected = string.Concat(text.Select(c => string.Equals(c.ToString(), old, ignoreCase) ? with : c.ToString()));
#endif
            if (new Stringlet("k" + text + "k", 1, text.Length).Replace(old, with, ignoreCase) != expected) throw new DiffException($"{Slice.Escape(text)}, {Slice.Escape(old)} to {with}");
        }
    }

    /// <summary>Every character next to an ASCII one, sought as its other cases and as the characters that follow it.</summary>
    [Test]
    public void SearchIgnoringCaseForEachCharacterMatchesString()
    {
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        for (int c = 0x80; c < 0xFFFF; c++)
        {
            char one = (char)c;
            string text = $"-x{one}y-";
            var view = new Stringlet(text, 1, 3);
            foreach (char other in new[] { char.ToUpperInvariant(one), char.ToLowerInvariant(one), (char)(c + 1), (char)(c ^ 0x20) })
            {
                string value = $"{other}Y";
                int first = text.IndexOf(value, ignoreCase), last = text.LastIndexOf(value, ignoreCase);
                if (view.IndexOf(value, ignoreCase) != (first < 0 ? -1 : first - 1) || view.LastIndexOf(value, ignoreCase) != (last < 0 ? -1 : last - 1)) throw new DiffException($"U+{c:X4} and U+{(int)other:X4}");
            }
        }
    }

    /// <summary>The searches ignoring case rest on this: an ASCII character equals only itself and, for a letter, its other case.</summary>
    [Test]
    public void AsciiEqualsOnlyItsTwoCasesIgnoringCase()
    {
        string[] characters = Enumerable.Range(0, 0x10000).Select(c => ((char)c).ToString()).ToArray();
        for (int ascii = 0; ascii < 0x80; ascii++)
        {
            char a = (char)ascii, other = (a | 0x20) is >= 'a' and <= 'z' ? (char)(a ^ 0x20) : a;
            string alone = characters[ascii];
            for (int c = 0; c <= 0xFFFF; c++)
            {
                char b = (char)c;
                bool equal = a == b || string.Equals(alone, characters[c], StringComparison.OrdinalIgnoreCase);
                if (equal != (b == a || b == other)) throw new DiffException($"U+{ascii:X4} and U+{c:X4}");
            }
        }
    }

    [Test]
    public async Task LastIndexOfString()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, int a, int b, StringComparison c) = t;
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.LastIndexOf(n), () => s.View.LastIndexOf(n), () => $"{s}.LastIndexOf({Slice.Escape(n)})");
                Diff.Same(() => s.Str.LastIndexOf(n, a), () => s.View.LastIndexOf(n, a), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {a})");
                Diff.Same(() => s.Str.LastIndexOf(n, a, b), () => s.View.LastIndexOf(n, a, b), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {a}, {b})");
                Diff.Same(() => s.Str.LastIndexOf(n, c), () => s.View.LastIndexOf(n, c), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {c})");
                Diff.Same(() => s.Str.LastIndexOf(n, a, c), () => s.View.LastIndexOf(n, a, c), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {a}, {c})");
                Diff.Same(() => s.Str.LastIndexOf(n, a, b, c), () => s.View.LastIndexOf(n, a, b, c), () => $"{s}.LastIndexOf({Slice.Escape(n)}, {a}, {b}, {c})");
            });
        }, iter: Iter);
        await Task.CompletedTask;
    }

    [Test]
    public async Task CopyingMembers()
    {
        Gen.Select(Inputs.Slice, Inputs.Index, Inputs.Index, Inputs.Index).Sample(t =>
        {
            (Slice s, int a, int b, int d) = t;
            Diff.Same(() => s.Str.ToCharArray(), () => s.View.ToCharArray(), () => $"{s}.ToCharArray()");
            Diff.Same(() => s.Str.ToCharArray(a, b), () => s.View.ToCharArray(a, b), () => $"{s}.ToCharArray({a}, {b})");
            Diff.Same(() => { char[] dest = new char[8]; s.Str.CopyTo(a, dest, d, b); return dest; },
                      () => { char[] dest = new char[8]; s.View.CopyTo(a, dest, d, b); return dest; }, () => $"{s}.CopyTo({a}, char[8], {d}, {b})");
#if NET6_0_OR_GREATER
            Diff.Same(() => { char[] dest = new char[Math.Max(0, b)]; s.Str.CopyTo(dest.AsSpan()); return dest; },
                      () => { char[] dest = new char[Math.Max(0, b)]; s.View.CopyTo(dest.AsSpan()); return dest; }, () => $"{s}.CopyTo(span[{b}])");
            Diff.Same(() => s.Str.TryCopyTo(new char[Math.Max(0, b)]), () => s.View.TryCopyTo(new char[Math.Max(0, b)]), () => $"{s}.TryCopyTo(span[{b}])");
#endif
        }, iter: 2000);
        await Task.CompletedTask;
    }

    [Test]
    public async Task PinnableReferencePointsAtView()
    {
        var s = new Stringlet("abcdef", 2, 3);
        char first, last;
        bool nullForDefault;
        unsafe
        {
            fixed (char* p = s)
            {
                first = p[0];
                last = p[2];
            }
            fixed (char* p = default(Stringlet))
            {
                nullForDefault = p == null;
            }
        }
        await Assert.That(first).IsEqualTo('c');
        await Assert.That(last).IsEqualTo('e');
        await Assert.That(nullForDefault).IsTrue();
    }
}
