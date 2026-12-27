using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

public class TransformTests
{
    private const int Iter = 800;

    private static Gen<(Slice s, string n, int a, int b)> Cases =>
        Inputs.Slice.SelectMany(s => Gen.Select(Inputs.NeedleFor(s), Inputs.Index, Inputs.Index).Select(t => (s, t.Item1, t.Item2, t.Item3)));

    /// <summary>
    /// One character replaced with a string, for every pattern of matches in short text and on both sides of the lengths of text
    /// (12) and replacement (2) up to which it is done character by character.
    /// </summary>
    [Test]
    public void ReplacingOneCharacterInShortTextMatchesString()
    {
        for (int length = 1; length <= 14; length++)
        {
            for (int pattern = 0; pattern < 1 << length; pattern += length > 10 ? 7 : 1)
            {
                var chars = new char[length];
                for (int i = 0; i < length; i++) chars[i] = (pattern >> i & 1) != 0 ? 'o' : (char)('a' + i);
                string text = new(chars);
                var view = new Stringlet("o" + text + "o", 1, length);
                foreach (string? newValue in new[] { null, "", "x", "oo", "xyz" })
                {
                    if (view.Replace("o", newValue) != text.Replace("o", newValue)) throw new DiffException($"{text}: o to {newValue ?? "null"}");
                }
            }
        }
    }

    /// <summary>
    /// Replacing ignoring case, against a search and append on a string: old values that overlap themselves, from no match to
    /// more than the .NET Framework build keeps on the stack (16) or first rents room for (256), with and without text outside
    /// ASCII, and with characters just outside the view that would complete a match.
    /// </summary>
    [Test]
    public void ReplaceIgnoringCaseMatchesSearchAndAppend()
    {
        var random = new Random(11);
        string[] olds = ["a", "AB", "aA", "aba", "[", "{", "B1", "\u00E9", "a\u00C9"], news = ["", "x", "ab", "a longer new value"];
        for (int round = 0; round < 1500; round++)
        {
            string alphabet = round % 3 == 0 ? "aAbB1[{\u00E9\u00C9" : "aAaAbB1[{";
            var chars = new char[round % 50 == 0 ? random.Next(500, 1500) : random.Next(0, 60)];
            for (int i = 0; i < chars.Length; i++) chars[i] = alphabet[random.Next(alphabet.Length)];
            string text = new(chars), newValue = news[round % news.Length];
            foreach (string old in olds)
            {
                var expected = new StringBuilder();
                int from = 0;
                for (int at; (at = text.IndexOf(old, from, StringComparison.OrdinalIgnoreCase)) >= 0; from = at + old.Length) expected.Append(text, from, at - from).Append(newValue);
                expected.Append(text, from, text.Length - from);
                Stringlet actual = new Stringlet("a" + text + "ba", 1, text.Length).Replace(new Stringlet("a" + old + "b", 1, old.Length), new Stringlet("<" + newValue + ">", 1, newValue.Length), StringComparison.OrdinalIgnoreCase);
                if (actual != expected.ToString()) throw new DiffException($"{Slice.Escape(text)}: {Slice.Escape(old)} to {newValue}");
            }
        }
    }

    /// <summary>
    /// Concat and Join of arrays, lists and other collections of views, with empty and null ones among them. When one view alone
    /// has text, Concat returns that view, not a copy.
    /// </summary>
    [Test]
    public void ConcatAndJoinOfCollectionsMatchString()
    {
        var random = new Random(3);
        for (int round = 0; round < 2000; round++)
        {
            var strings = new string?[random.Next(0, 12)];
            var views = new Stringlet[strings.Length];
            for (int i = 0; i < strings.Length; i++)
            {
                int length = random.Next(3) == 0 ? 0 : random.Next(0, 40);
                string text = new((char)('a' + i), length);
                strings[i] = random.Next(8) == 0 ? null : text;
                views[i] = strings[i] is null ? default : new Stringlet("<" + text + ">", 1, length);
            }
            string all = string.Concat(strings), joined = string.Join(", ", strings);
            var list = new List<Stringlet>(views);
            bool same = Stringlet.Concat(views) == all && Stringlet.Concat(list) == all && Stringlet.Concat(new Queue<Stringlet>(views)) == all
                && Stringlet.Join(", ", (IEnumerable<Stringlet>)views) == joined && Stringlet.Join(", ", list) == joined && Stringlet.Join(", ", new Queue<Stringlet>(views)) == joined;
            if (!same) throw new DiffException($"{Slice.Escape(joined)}");
        }

        var only = new Stringlet("<text>", 1, 4);
        Stringlet result = Stringlet.Concat(new[] { default, Stringlet.Empty, only, Stringlet.Empty, default });
        if (!ReferenceEquals(result.OriginalString, only.OriginalString)) throw new DiffException("the only view with text was copied");
    }

    /// <summary>
    /// Trimming sets of characters on both sides of the size at which the method changes, from views whose
    /// neighbouring characters are in the set too.
    /// </summary>
    [Test]
    public void TrimmingSetsOfEverySizeMatchesString()
    {
        foreach (int size in new[] { 1, 2, 3, 6, 7, 10, 11, 40 })
        {
            var set = new char[size];
            for (int i = 0; i < size; i++) set[i] = (char)(i % 2 == 0 ? '!' + i : 0x100 + i);
            foreach (string middle in new[] { "", "w", "w" + set[0] + "x" })
            {
                for (int before = 0; before <= size + 1; before++)
                {
                    foreach (int after in new[] { 0, 1, size })
                    {
                        string text = "";
                        for (int i = 0; i < before; i++) text += set[i % size];
                        text += middle;
                        for (int i = 0; i < after; i++) text += set[size - 1 - i];
                        var view = new Stringlet(set[0] + text + set[0], 1, text.Length);
                        bool same = view.Trim(set) == text.Trim(set) && view.TrimStart(set) == text.TrimStart(set) && view.TrimEnd(set) == text.TrimEnd(set);
                        if (!same) throw new DiffException($"{size} characters to trim from {Slice.Escape(text)}");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Replace(string, string), which .NET Framework runs on the pinned strings: 0 to 20 matches, 272 and 800 (it keeps 16 on the
    /// stack and starts with 256 more), gaps and new values around its copying limit of 16 characters, texts around 64 and 512
    /// characters, and characters just outside the view that would complete a match.
    /// </summary>
    [Test]
    public void ReplaceOfStringsWithAnyNumberOfMatchesMatchesString()
    {
        foreach (string old in new[] { ",", ", ", "<=>", "aab" })
        {
            foreach (int matches in Enumerable.Range(0, 21).Concat([271, 272, 273, 800]))
            {
                foreach (int gap in matches > 20 ? new[] { 0, 1, 2 } : [0, 1, 3, 4, 5, 15, 16, 17, 24, 25, 26, 40])
                {
                    string text = string.Concat(Enumerable.Repeat(new string('a', gap) + old, matches)) + old.Substring(0, old.Length - 1) + new string('a', gap + 1);
                    var view = new Stringlet(old.Substring(1) + text + old, old.Length - 1, text.Length);
                    var oldView = new Stringlet("a" + old + "a", 1, old.Length);
                    foreach (string value in new[] { "", ";", "; ", "0123456789abcdef", "0123456789abcdefg", old })
                    {
                        var valueView = new Stringlet("(" + value + ")", 1, value.Length);
                        string expected = text.Replace(old, value), actual = view.Replace(oldView, valueView).ToString();
                        if (actual != expected) throw new DiffException($"{matches} of \"{old}\" with gaps of {gap}, replaced by \"{value}\"");
                    }
                }
            }
        }
    }

    /// <summary>CopyTo and ToCharArray, which .NET Framework runs on the string itself: every length around the copying limit, with nothing written past the end.</summary>
    [Test]
    public void CopiesOfEveryLengthMatchString()
    {
        string all = string.Concat(Enumerable.Range(0, 400).Select(i => (char)(0x100 + i)));
        foreach (int length in Enumerable.Range(0, 40).Concat([64, 255, 256, 300]))
        {
            foreach (int start in new[] { 0, 1, 7 })
            {
                var view = new Stringlet(all, 5, length + start + 2);
                string expected = all.Substring(5 + start, length);
                char[] byArray = new char[length + 4], bySpan = new char[length + 4], tried = new char[length + 4];
                view.CopyTo(start, byArray, 2, length);
                view.Slice(start, length).CopyTo(bySpan.AsSpan(2, length));
                bool fits = view.Slice(start, length).TryCopyTo(tried.AsSpan(2));
                string framed = "\0\0" + expected + "\0\0";
                if (!fits || new string(byArray) != framed || new string(bySpan) != framed || new string(tried) != framed || new string(view.ToCharArray(start, length)) != expected)
                    throw new DiffException($"copies of {length} characters from {start}");
            }
        }
    }

    /// <summary>
    /// Join over an array, which .NET Framework copies from the pinned strings, parts of up to 16 characters in a loop: every
    /// part length around that, separators of 0 to 3 characters, and null and empty parts.
    /// </summary>
    [Test]
    public void JoinOfPartsOfEveryLengthMatchesString()
    {
        const string Source = "<The quick brown fox jumps over the lazy dog>";
        for (int length = 0; length <= 20; length++)
        {
            foreach (int?[] sizes in new int?[][] { [], [length], [null], [length, 3], [0, length, null, 1, length], [length, 17, length, 16, 0], [null, null] })
            {
                string?[] strings = sizes.Select((n, i) => n is int size ? Source.Substring(i + 1, size) : null).ToArray();
                Stringlet[] views = sizes.Select((n, i) => n is int size ? new Stringlet(Source, i + 1, size) : default).ToArray();
                foreach (string separator in new[] { "", ",", ", ", " | ", " a longer separator " })
                {
                    var view = new Stringlet("(" + separator + ")", 1, separator.Length);
                    string label = $"Join(\"{separator}\", [{string.Join("|", strings)}])";
                    Diff.Same(() => string.Join(separator, strings), () => Stringlet.Join(view, views).ToString(), () => label);
                    if (separator.Length == 1)
                        Diff.Same(() => string.Join(separator, strings), () => Stringlet.Join(separator[0], views).ToString(), () => label + " by a character");
                }
            }
        }
    }

    [Test]
    public async Task SubstringAndRemoveMatchString()
    {
        Cases.Sample(t =>
        {
            (Slice s, _, int a, int b) = t;
            Diff.Same(() => s.Str.Substring(a), () => s.View.Substring(a), () => $"{s}.Substring({a})");
            Diff.Same(() => s.Str.Substring(a, b), () => s.View.Substring(a, b), () => $"{s}.Substring({a}, {b})");
            Diff.Same(() => s.Str.Remove(a), () => s.View.Remove(a), () => $"{s}.Remove({a})");
            Diff.Same(() => s.Str.Remove(a, b), () => s.View.Remove(a, b), () => $"{s}.Remove({a}, {b})");
        }, iter: 3000);
        Stringlet v = new("xxhelloxx", 2, 5);
        await Assert.That(ReferenceEquals(v.Substring(1).OriginalString, v.OriginalString)).IsTrue();
        await Assert.That(ReferenceEquals(v.Remove(3).OriginalString, v.OriginalString)).IsTrue();
        await Assert.That(ReferenceEquals(v.Remove(0, 2).OriginalString, v.OriginalString)).IsTrue();
        await Assert.That(v.Remove(1, 2).ToString()).IsEqualTo("hlo");
    }

    [Test]
    public async Task TrimMatchesString()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, _, _) = t;
            char[] chars = n.ToCharArray();
            char c = n.Length > 0 ? n[0] : ' ';
            Diff.Same(() => s.Str.Trim(), () => s.View.Trim(), () => $"{s}.Trim()");
            Diff.Same(() => s.Str.TrimStart(), () => s.View.TrimStart(), () => $"{s}.TrimStart()");
            Diff.Same(() => s.Str.TrimEnd(), () => s.View.TrimEnd(), () => $"{s}.TrimEnd()");
            Diff.Same(() => s.Str.Trim(chars), () => s.View.Trim(chars), () => $"{s}.Trim({Slice.Escape(n)})");
            Diff.Same(() => s.Str.TrimStart(chars), () => s.View.TrimStart(chars), () => $"{s}.TrimStart({Slice.Escape(n)})");
            Diff.Same(() => s.Str.TrimEnd(chars), () => s.View.TrimEnd(chars), () => $"{s}.TrimEnd({Slice.Escape(n)})");
            Diff.Same(() => s.Str.Trim(c), () => s.View.Trim(c), () => $"{s}.Trim('{c}')");
            Diff.Same(() => s.Str.TrimStart(c), () => s.View.TrimStart(c), () => $"{s}.TrimStart('{c}')");
            Diff.Same(() => s.Str.TrimEnd(c), () => s.View.TrimEnd(c), () => $"{s}.TrimEnd('{c}')");
        }, iter: Iter);
        Stringlet v = new("  hi  ");
        await Assert.That(ReferenceEquals(v.Trim().OriginalString, v.OriginalString)).IsTrue();
        await Assert.That(new Stringlet("xxhixx").Trim((char[]?)null).ToString()).IsEqualTo("xxhixx");
        await Assert.That(new Stringlet(" \thi\t ").Trim(Array.Empty<char>()).ToString()).IsEqualTo("hi");
    }

#if NET6_0_OR_GREATER
    /// <summary>
    /// A one-character old value under OrdinalIgnoreCase: long ASCII text (the two-case path), and text with characters
    /// whose ordinal case may meet an ASCII letter (U+017F, U+0131, U+212A), which takes the general search.
    /// </summary>
    [Test]
    public void ReplaceOneCharIgnoreCaseMatchesString() =>
        Gen.Select(Gen.OneOf(Gen.String[Gen.Char["aAeEsSiIkK,"], 0, 300], Gen.String[Gen.Char["eEsS\u017F\u0131iIkK\u212A"], 0, 40]),
                   Gen.OneOfConst("e", "E", "s", "S", "i", "I", "k", ",", "\u017F"), Gen.OneOfConst("", "3", "<>")).Sample((text, old, replacement) =>
        {
            var view = new Stringlet("[" + text + "]", 1, text.Length);
            Diff.Same(() => text.Replace(old, replacement, StringComparison.OrdinalIgnoreCase),
                      () => view.Replace(old, replacement, StringComparison.OrdinalIgnoreCase),
                      () => $"{Slice.Escape(text)}.Replace({Slice.Escape(old)}, {Slice.Escape(replacement)}, OrdinalIgnoreCase)");
        }, iter: 3000);
#endif

    /// <summary>A one-character old value over long, match-dense text: every vector width and more than 128 matches.</summary>
    [Test]
    public void ReplaceOneCharMatchesStringOnLongText() =>
        Gen.Select(Gen.String[Gen.Char["ab,"], 0, 400], Gen.Int[0, 5], Gen.OneOfConst("", "-", "<>", ",,", "xyz")).Sample((text, start, replacement) =>
        {
            start = Math.Min(start, text.Length);
            string str = text.Substring(start);
            var view = new Stringlet(text, start, text.Length - start);
            Diff.Same(() => str.Replace(",", replacement), () => view.Replace(",", replacement), () => $"{Slice.Escape(str)}.Replace(\",\", {Slice.Escape(replacement)})");
        }, iter: 2000);

    [Test]
    public async Task ReplaceMatchesString()
    {
        Gen<StringComparison> cmp = Inputs.Comparison;
        Cases.SelectMany(t => cmp.Select(c => (t.s, t.n, t.a, c))).Sample(t =>
        {
            (Slice s, string n, int a, StringComparison c) = t;
            string replacement = a % 3 == 0 ? "" : a % 3 == 1 ? "<>" : "\u0131";
            char ch = n.Length > 0 ? n[0] : 'a';
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.Replace(ch, '#'), () => s.View.Replace(ch, '#'), () => $"{s}.Replace('{ch}', '#')");
                Diff.Same(() => s.Str.Replace(n, replacement), () => s.View.Replace(n, replacement), () => $"{s}.Replace({Slice.Escape(n)}, {Slice.Escape(replacement)})");
#if NET6_0_OR_GREATER || STRINGLET_NETSTANDARD
                Diff.Same(() => s.Str.Replace(n, replacement, c), () => s.View.Replace(n, replacement, c), () => $"{s}.Replace({Slice.Escape(n)}, {Slice.Escape(replacement)}, {c})");
                Diff.Same(() => s.Str.Replace(n, replacement, true, CultureInfo.InvariantCulture), () => s.View.Replace(n, replacement, true, CultureInfo.InvariantCulture), () => $"{s}.Replace({Slice.Escape(n)}, {Slice.Escape(replacement)}, true, Invariant)");
                Diff.Same(() => s.Str.Replace(n, replacement, false, null), () => s.View.Replace(n, replacement, false, null), () => $"{s}.Replace({Slice.Escape(n)}, {Slice.Escape(replacement)}, false, null)");
#endif
            });
        }, iter: Iter);
        await Assert.That(() => ((Stringlet)"a").Replace((string)null!, "b")).Throws<ArgumentNullException>();
        await Assert.That(() => ((Stringlet)"a").Replace("", "b")).Throws<ArgumentException>();
        Stringlet v = new("xxhelloxx", 2, 5);
        Stringlet same = v.Replace("zz", "y");
        await Assert.That(ReferenceEquals(same.OriginalString, v.OriginalString) && same.Start == 2).IsTrue();
        await Assert.That(v.Replace("l", (string?)null).ToString()).IsEqualTo("heo");
    }

#if NETFRAMEWORK
    [Test]
    public async Task ReplaceWithComparisonOnNetFrameworkUsesFallback()
    {
        // .NET Framework has no string.Replace(string, string, StringComparison); the portable fallback must still work.
        await Assert.That(new Stringlet("xxHeLLo hello", 2, 11).Replace("HELLO", "bye", StringComparison.OrdinalIgnoreCase).ToString()).IsEqualTo("bye bye");
        await Assert.That(new Stringlet("a-b-c").Replace("-", "+", StringComparison.InvariantCulture).ToString()).IsEqualTo("a+b+c");
        await Assert.That(new Stringlet("abc").Replace("x", "y", true, CultureInfo.InvariantCulture).ToString()).IsEqualTo("abc");
    }

    /// <summary>
    /// By culture a match can be longer or shorter than the text sought. The expected results are those of string.Replace on modern .NET
    /// with DOTNET_SYSTEM_GLOBALIZATION_USENLS=1, which searches with Windows as .NET Framework does.
    /// </summary>
    [Test]
    [Arguments("de-DE", false, "strasse", "\u00DF", "stra_e")]
    [Arguments("de-DE", false, "stra\u00DFe", "ss", "stra_e")]
    [Arguments("de-DE", false, "Fu\u00DF", "ss", "Fu_")]
    [Arguments("de-DE", true, "STRASSE stra\u00DFe", "\u00DF", "STRA_E stra_e")]
    [Arguments("en-US", false, "cafe\u0301s", "\u00E9", "caf_s")]
    [Arguments("en-US", false, "caf\u00E9s", "e\u0301", "caf_s")]
    [Arguments("", false, "co\u00ADop coop", "coop", "_ _")]
    [Arguments("", false, "abc", "\u00AD", "abc")]
    [Arguments("", false, "a\u00ADbc", "a\u200D", "_bc")]
    [Arguments("", true, "\uFB01x", "FI", "_x")]
    [Arguments("hu-HU", false, "asszony", "sz", "a__ony")]
    [Arguments("tr-TR", true, "I\u0131i\u0130", "i", "I\u0131__")]
    [Arguments("hu-HU", true, "SSsz\u0301", "sz", "S_sz\u0301")]
    [Arguments("hu-HU", true, "\u00E6sszse-ae", "\u00E6sz", "_szse-ae")]
    [Arguments("hu-HU", false, "eddzs", "dzs", "e__")]
    [Arguments("en-US", true, "ss\0ss", "\u00DF\0", "_ss")]
    [Arguments("de-DE", false, "\u03C2\u212A\0", "K\0", "\u03C2_")]
    [Arguments("cs-CZ", true, "\u0131dzsae\0", "\u00C6\0", "\u0131dzs_")]
    [Arguments("da-DK", false, "e-ee\u0301\0e\u0301", "\u00E9\0", "e-e_e\u0301")]
    [Arguments("lt-LT", true, "ddzsSSI\u212A\u200D\0", "K\u00AD", "ddzsSSI_\0")]
    [Arguments("", false, "\u00E9\u200D\u200DK", "e\u0301\u200D", "_\u200DK")]
    [Arguments("", true, "Kss\0\0", "\0\0\u00AD", "Kss_")]
    [Arguments("", true, "word WORD wOrd", "Word", "_ _ _")]
    public async Task ReplaceByCultureOnNetFrameworkReplacesTheWholeMatch(string culture, bool ignoreCase, string text, string oldValue, string expected)
    {
        CultureInfo info = CultureInfo.GetCultureInfo(culture);
        var view = new Stringlet("s" + text + "s", 1, text.Length);
        await Assert.That(view.Replace(oldValue, "_", ignoreCase, info).ToString()).IsEqualTo(expected);
        CultureInfo current = CultureInfo.CurrentCulture;
        string byComparison;
        try
        {
            CultureInfo.CurrentCulture = info;
            byComparison = view.Replace(oldValue, "_", ignoreCase ? StringComparison.CurrentCultureIgnoreCase : StringComparison.CurrentCulture).ToString();
        }
        finally
        {
            CultureInfo.CurrentCulture = current;
        }
        await Assert.That(byComparison).IsEqualTo(expected);
    }
#endif

    [Test]
    public async Task InsertMatchesString()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, int a, _) = t;
            Diff.Same(() => s.Str.Insert(a, n), () => s.View.Insert(a, n), () => $"{s}.Insert({a}, {Slice.Escape(n)})");
        }, iter: 2000);
        await Assert.That(() => ((Stringlet)"a").Insert(0, (string)null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task CaseMappingMatchesString()
    {
        Inputs.Slice.Sample(s =>
        {
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.ToUpper(), () => s.View.ToUpper(), () => $"{s}.ToUpper()");
                Diff.Same(() => s.Str.ToLower(), () => s.View.ToLower(), () => $"{s}.ToLower()");
                Diff.Same(() => s.Str.ToUpperInvariant(), () => s.View.ToUpperInvariant(), () => $"{s}.ToUpperInvariant()");
                Diff.Same(() => s.Str.ToLowerInvariant(), () => s.View.ToLowerInvariant(), () => $"{s}.ToLowerInvariant()");
            });
            foreach (string name in Diff.CultureNames)
            {
                CultureInfo ci = CultureInfo.GetCultureInfo(name);
                Diff.Same(() => s.Str.ToUpper(ci), () => s.View.ToUpper(ci), () => $"{s}.ToUpper({name})");
                Diff.Same(() => s.Str.ToLower(ci), () => s.View.ToLower(ci), () => $"{s}.ToLower({name})");
            }
        }, iter: Iter);
        Stringlet upper = new("xABCx", 1, 3);
        Stringlet same = upper.ToUpperInvariant();
        await Assert.That(ReferenceEquals(same.OriginalString, upper.OriginalString)).IsTrue();
    }

    [Test]
    public async Task InvariantCasingConvertsTheTextAfterAnAsciiRun()
    {
        // ASCII letters, then letters outside ASCII (one of them a surrogate pair), then ASCII again.
        foreach (string text in new[] { "abcdefghijklmnopqrstuvwxyz éσ\uD801\uDC28ß ok", "ABCDEFGHIJKLMNOPQRSTUVWXYZ ÉΣ\uD801\uDC00 OK", "aé", "Aİ" })
        {
            var view = new Stringlet("[" + text + "]", 1, text.Length);
            await Assert.That(view.ToUpperInvariant().ToString()).IsEqualTo(text.ToUpperInvariant());
            await Assert.That(view.ToLowerInvariant().ToString()).IsEqualTo(text.ToLowerInvariant());
        }
    }

    /// <summary>
    /// Casing by many cultures, more than the .NET Framework build keeps tables for, of text whose parts take different paths:
    /// ASCII, Latin-1, alphabets with case, scripts without, and surrogate pairs with a case (U+10428), without one, and alone.
    /// </summary>
    [Test]
    public void CasingByManyCulturesMatchesString()
    {
        string[] parts = ["words of text ", "WORDS OF TEXT ", "\u00E0\u00DF\u00B5\u00FF\u00D7 ", "\u03BB\u03CC\u03B3\u03BF\u03C2 ", "\u039B\u03A3 ", "iI\u0130\u0131 ", "\u4E2D\u6587 12-34 ", "\uD83D\uDE00\uD83D ", "\uD801\uDC28\uD801\uDC00", "\uDC28\uD801 \0a"];
        string[] cultures = ["", "en-US", "tr-TR", "az-Latn-AZ", "lt-LT", "el-GR", "de-DE", "nl-NL", "ru-RU", "ja-JP", "fr-FR", "tr", "hy-AM"];
        foreach (string name in cultures)
        {
            var culture = new CultureInfo(name);
            foreach (string first in parts)
            {
                foreach (string second in parts)
                {
                    string all = "x" + first + second + first + "i\u0131";
                    for (int start = 1; start < 6; start++)
                    {
                        for (int length = 0; length <= all.Length - start; length += length < 10 ? 1 : 5)
                        {
                            string text = all.Substring(start, length);
                            var view = new Stringlet(all, start, length);
                            Stringlet upper = view.ToUpper(culture), lower = view.ToLower(culture);
                            if (upper.ToString() != text.ToUpper(culture) || lower.ToString() != text.ToLower(culture)) throw new DiffException($"casing of {Slice.Escape(text)} by '{name}'");
                            if (upper == view && !ReferenceEquals(upper.OriginalString, all) && length > 0) throw new DiffException($"a new string for unchanged {Slice.Escape(text)}");
                            CultureInfo current = CultureInfo.CurrentCulture;
                            CultureInfo.CurrentCulture = culture;
                            try
                            {
                                if (view.ToString(Casing.Upper) != text.ToUpper(culture) || view.ToString(Casing.Lower) != text.ToLower(culture)
                                    || view.ToString(Casing.UpperInvariant) != text.ToUpperInvariant() || view.ToString(Casing.LowerInvariant) != text.ToLowerInvariant())
                                    throw new DiffException($"ToString(Casing) of {Slice.Escape(text)} by '{name}'");
                            }
                            finally
                            {
                                CultureInfo.CurrentCulture = current;
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>Casing into a span and into both builders equals string's, for every casing and length, with nothing written past the end.</summary>
    [Test]
    public void CasingIntoSpansAndBuildersMatchesString()
    {
        string[] texts = ["Words OF text, with `@[{ around the letters", "W\u00F6rds \u00C0f \u00B5text \u00FF\u0178", "\u03BB\u03CC\u03B3\u03BF\u03C2 \u039B\u03A3 abc", "ok \uD83D\uDE00, Yes \uD801\uDC28\uD801\uDC00 no \uD83D", "\u4E2D\u6587 i\u0130\u0131I"];
        static string Ascii(string s, bool upper) => new(s.Select(c => upper ? c is >= 'a' and <= 'z' ? (char)(c - 32) : c : c is >= 'A' and <= 'Z' ? (char)(c + 32) : c).ToArray());
        CultureInfo current = CultureInfo.CurrentCulture;
        try
        {
            foreach (string name in new[] { "en-US", "tr-TR", "" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(name);
                foreach (string all in texts)
                {
                    for (int start = 0; start < 5; start++)
                    {
                        for (int length = 0; length <= all.Length - start; length++)
                        {
                            string text = all.Substring(start, length);
                            var view = new Stringlet(all, start, length);
                            foreach ((Casing casing, string expected) in new[]
                            {
                                (Casing.Upper, text.ToUpper()), (Casing.Lower, text.ToLower()), (Casing.UpperInvariant, text.ToUpperInvariant()),
                                (Casing.LowerInvariant, text.ToLowerInvariant()), (Casing.UpperAscii, Ascii(text, true)), (Casing.LowerAscii, Ascii(text, false)),
                            })
                            {
                                var destination = new char[length + 2];
                                bool fits = view.TryCopyTo(destination.AsSpan(1), casing);
                                using var builder = new StringletBuilder();
                                builder.Append(view, casing);
                                if (!fits || new string(destination) != "\0" + expected + "\0" || builder.ToString() != expected || view.ToString(casing) != expected)
                                    throw new DiffException($"{casing} of {Slice.Escape(text)} by '{name}'");
                            }
                        }
                    }
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = current;
        }
    }

#if NETFRAMEWORK
    /// <summary>
    /// The casing tables of the .NET Framework build equal every culture's own casing, for the characters of the alphabets in
    /// each culture and for all of UTF-16 in some. Through reflection, as a build without STRINGLET_UNSAFE has no tables.
    /// </summary>
    [Test]
    public void CultureCasingTablesMatchEveryCulture()
    {
        Type? type = typeof(Stringlet).Assembly.GetType("Stringlets.CultureCasing");
        if (type is null) return;
        var create = type.GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Single();
        var change = type.GetMethod("TryChange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        static string Range(int from, int to) => new(Enumerable.Range(from, to - from).Select(c => (char)c).Where(c => !char.IsSurrogate(c)).ToArray());
        string alphabets = Range(0, 0x600) + Range(0x10A0, 0x1100) + Range(0x1E00, 0x2200) + Range(0x2C00, 0x2E00), everything = Range(0, 0x10000);
        string pairs = string.Concat(Enumerable.Range(0x1F000, 0x1000).Select(char.ConvertFromUtf32));
        foreach (CultureInfo culture in CultureInfo.GetCultures(CultureTypes.AllCultures))
        {
            bool full = culture.Name is "" or "en-US" or "tr-TR" or "az-Latn-AZ" or "lt-LT" or "el-GR" or "ka-GE";
            object tables = create.Invoke([culture.TextInfo]);
            foreach (string text in full ? new[] { everything, pairs } : [alphabets])
            {
                foreach (bool upper in new[] { true, false })
                {
                    object?[] arguments = ["<" + text + ">", 1, text.Length, upper, null];
                    string expected = upper ? culture.TextInfo.ToUpper(text) : culture.TextInfo.ToLower(text);
                    if (!(bool)change.Invoke(tables, arguments)! || ((string?)arguments[4] ?? text) != expected) throw new DiffException($"casing tables of '{culture.Name}'");
                }
            }
        }
    }
#endif

#if NET8_0_OR_GREATER
    /// <summary>The casing tables rest on this: every culture cases each character outside a surrogate pair whatever stands around it.</summary>
    [Test]
    public void CulturesCaseEachCharacterAlone()
    {
        static string Range(int from, int to) => new(Enumerable.Range(from, to - from).Select(c => (char)c).Where(c => !char.IsSurrogate(c)).ToArray());
        string alphabets = Range(0, 0x600) + Range(0x10A0, 0x1100) + Range(0x1E00, 0x2200) + Range(0x2C00, 0x2E00), everything = Range(0, 0x10000);
        foreach (CultureInfo culture in CultureInfo.GetCultures(CultureTypes.AllCultures))
        {
            TextInfo textInfo = culture.TextInfo;
            string text = culture.Name is "" or "en-US" or "lt-LT" or "el-GR" or "ka-GE" or "de-DE" or "nl-NL" ? everything : alphabets;
            if (string.Concat(text.Select(textInfo.ToUpper)) != text.ToUpper(culture) || string.Concat(text.Select(textInfo.ToLower)) != text.ToLower(culture))
                throw new DiffException($"casing of single characters by '{culture.Name}'");
        }
    }
#endif

    /// <summary>Lengths on both sides of every block size, with nothing, one or two other runs at any position, and text that doesn't change.</summary>
    [Test]
    public void CasingOfEveryLengthMatchesString()
    {
        string[] others = ["", "\u00E9", "\u00C9", "\u03B1\u03A9", "\u4E2D", "\uD801\uDC28", "\uD83D"];
        var culture = CultureInfo.GetCultureInfo("en-US");
        var random = new Random(5);
        foreach (string letters in new[] { "abcxyzABCXYZ09 @[`{~", "ABCXYZ09 @[`{~", "abcxyz09 @[`{~" })
        {
            for (int length = 0; length <= 150; length++)
            {
                foreach (string other in others)
                {
                    string text = new(Enumerable.Range(0, length).Select(_ => letters[random.Next(letters.Length)]).ToArray());
                    text = text.Insert(random.Next(length + 1), other);
                    if (length % 2 == 1) text = text.Insert(random.Next(length + 1), other);
                    string all = "<" + text + ">";
                    var view = new Stringlet(all, 1, text.Length);
                    foreach ((string expected, Stringlet actual) in new[]
                    {
                        (text.ToUpper(culture), view.ToUpper(culture)), (text.ToLower(culture), view.ToLower(culture)),
                        (text.ToUpperInvariant(), view.ToUpperInvariant()), (text.ToLowerInvariant(), view.ToLowerInvariant()),
                    })
                    {
                        if (actual.ToString() != expected) throw new DiffException($"casing of {Slice.Escape(text)}");
                        if (expected == text && !ReferenceEquals(actual.OriginalString, all)) throw new DiffException($"a new string for unchanged {Slice.Escape(text)}");
                    }
                    foreach ((Casing casing, string expected) in new[]
                    {
                        (Casing.Upper, text.ToUpper()), (Casing.Lower, text.ToLower()),
                        (Casing.UpperInvariant, text.ToUpperInvariant()), (Casing.LowerInvariant, text.ToLowerInvariant()),
                    })
                    {
                        var copy = new char[text.Length + 1];
                        view.CopyTo(copy, casing);
                        if (view.ToString(casing) != expected || new string(copy) != expected + "\0") throw new DiffException($"{casing} of {Slice.Escape(text)}");
                    }
                }
            }
        }
    }

    [Test]
    public async Task PaddingMatchesString()
    {
        Gen.Select(Inputs.Slice, Inputs.Index).Sample(t =>
        {
            (Slice s, int w) = t;
            Diff.Same(() => s.Str.PadLeft(w), () => s.View.PadLeft(w), () => $"{s}.PadLeft({w})");
            Diff.Same(() => s.Str.PadRight(w, '*'), () => s.View.PadRight(w, '*'), () => $"{s}.PadRight({w}, '*')");
        }, iter: 2000);
        for (int length = 0; length <= 9; length++)
        {
            for (int pad = 0; pad <= 9; pad++)
            {
                Stringlet view = length == 0 && pad % 2 == 0 ? default : new("<abcdefghi>", 1, length);
                string text = "abcdefghi".Substring(0, length);
                await Assert.That(view.PadLeft(length + pad, '\uFFFE').ToString()).IsEqualTo(text.PadLeft(length + pad, '\uFFFE'));
                await Assert.That(view.PadRight(length + pad, '\uFFFE').ToString()).IsEqualTo(text.PadRight(length + pad, '\uFFFE'));
            }
        }
        Stringlet v = new("xxabc", 2, 3);
        await Assert.That(ReferenceEquals(v.PadLeft(2).OriginalString, v.OriginalString)).IsTrue();
    }

    /// <summary>
    /// Form C of text below U+0300, which skips the runtime's check: every pair of such characters is already in form C, and a
    /// later character at any position of a longer text is still found.
    /// </summary>
    [Test]
    public async Task NormalizationBelowCombiningMarksMatchesString()
    {
        var text = new System.Text.StringBuilder();
        for (int first = 1; first < 0x300; first++)
        {
            text.Clear();
            for (int second = 1; second < 0x300; second++) text.Append((char)first).Append((char)second);
            string pairs = text.ToString();
            if (!pairs.IsNormalized() || !new Stringlet("e" + pairs + "\u0301", 1, pairs.Length).IsNormalized()) throw new DiffException($"pairs of U+{first:X4}");
        }
        foreach (int length in new[] { 0, 1, 2, 3, 7, 8, 9, 15, 16, 17, 31, 32, 33, 40, 47, 48, 49 })
        {
            foreach (char filler in "e\u00E9\u02FF")
            {
                string plain = new(filler, length);
                var view = new Stringlet("e" + plain + "\u0301", 1, length);
                await Assert.That(view.IsNormalized()).IsTrue();
                await Assert.That(ReferenceEquals(view.Normalize().OriginalString, view.OriginalString)).IsTrue();
                for (int at = 0; at < length; at++)
                {
                    foreach (char late in "\u0300\u0301\u0344\u2126\u8300\uFB1D\uFFFD")
                    {
                        string changed = plain.Substring(0, at) + late + plain.Substring(at + 1);
                        var mixed = new Stringlet("e" + changed + "\u0301", 1, length);
                        if (mixed.IsNormalized() != changed.IsNormalized() || mixed.Normalize().ToString() != changed.Normalize()) throw new DiffException($"form C of {Slice.Escape(changed)}");
                        // The other forms only skip the runtime's check for ASCII text.
                        if (mixed.IsNormalized(NormalizationForm.FormD) != changed.IsNormalized(NormalizationForm.FormD)) throw new DiffException($"form D of {Slice.Escape(changed)}");
                    }
                }
            }
        }
    }

    /// <summary>Every character below U+0300 before every mark up to U+036F: alone, at the end, and between other characters.</summary>
    [Test]
    public void FormCOfEachLetterAndMarkMatchesString()
    {
        for (char mark = '\u0300'; mark < '\u0370'; mark++)
        {
            for (char letter = '\0'; letter < '\u0300'; letter++)
            {
                foreach (string text in new[] { $"{letter}{mark}", $"ab{letter}{mark}cd" })
                {
                    CheckFormC(text);
                }
            }
        }
    }

    /// <summary>Letters, single and double marks, other alphabets and lone surrogates, mixed at random.</summary>
    [Test]
    public void FormCOfMixedMarksMatchesString()
    {
        var random = new Random(23);
        string[][] kinds =
        {
            new[] { "a", "e", "o", " ", "\u00E9", "e\u0301", "o\u0308", "q\u0301", "a\u030A" },
            new[] { "a", "e\u0301", "e\u0323\u0302", "\u0301", "\u00EA\u0301", "\u0344", "e\u0340", "\u1100\u1161", "\u03B1\u0301" },
            new[] { "a", "e\u0301", "bc", "\uD83D\uDE00", "\uD800", "\uDC00", "\u20D0", "\uFFFE", "\uFB01" },
        };
        foreach (string[] kind in kinds)
        {
            for (int round = 0; round < 3000; round++) CheckFormC(string.Concat(Enumerable.Range(0, random.Next(1, 24)).Select(_ => kind[random.Next(kind.Length)])));
        }
    }

    private static void CheckFormC(string text)
    {
        var view = new Stringlet("e" + text + "\u0301", 1, text.Length);
        Diff.Same(() => text.Normalize(), () => view.Normalize(), () => $"{Slice.Escape(text)}.Normalize()");
        Diff.Same(() => text.IsNormalized(), () => view.IsNormalized(), () => $"{Slice.Escape(text)}.IsNormalized()");
    }

    [Test]
    public async Task NormalizationMatchesString()
    {
        var forms = new[] { NormalizationForm.FormC, NormalizationForm.FormD, NormalizationForm.FormKC, NormalizationForm.FormKD };
        Gen.Select(Inputs.Slice, Gen.Int[0, 3]).Sample(t =>
        {
            (Slice s, int f) = t;
            NormalizationForm form = forms[f];
            Diff.Same(() => s.Str.IsNormalized(), () => s.View.IsNormalized(), () => $"{s}.IsNormalized()");
            Diff.Same(() => s.Str.IsNormalized(form), () => s.View.IsNormalized(form), () => $"{s}.IsNormalized({form})");
            Diff.Same(() => s.Str.Normalize(), () => s.View.Normalize(), () => $"{s}.Normalize()");
            Diff.Same(() => s.Str.Normalize(form), () => s.View.Normalize(form), () => $"{s}.Normalize({form})");
        }, iter: Iter);
        await Assert.That(() => ((Stringlet)"a").Normalize((NormalizationForm)3)).Throws<ArgumentException>();
    }

#if NET6_0_OR_GREATER
    /// <summary>Long, newline-dense text: every vector width and a \r\n across each chunk boundary.</summary>
    [Test]
    public void ReplaceLineEndingsMatchesStringOnLongText() =>
        Gen.Select(Gen.String[Gen.Char["ab\r\n\f\v\u0085\u2028\u2029\u2027\u202A"], 0, 100], Gen.Int[0, 5], Gen.OneOfConst("\n", "\r\n", "\r", "", "\u2028", "<br>")).Sample((text, start, nl) =>
        {
            start = Math.Min(start, text.Length);
            string str = text.Substring(start);
            var view = new Stringlet(text, start, text.Length - start);
            Diff.Same(() => str.ReplaceLineEndings(nl), () => view.ReplaceLineEndings(nl), () => $"{Slice.Escape(str)}.ReplaceLineEndings({Slice.Escape(nl)})");
        }, iter: 3000);
#endif

    [Test]
    public async Task ReplaceLineEndingsMatchesString()
    {
#if NET6_0_OR_GREATER
        Gen.Select(Inputs.Slice, Inputs.ShortText).Sample(t =>
        {
            (Slice s, string nl) = t;
            Diff.Same(() => s.Str.ReplaceLineEndings(), () => s.View.ReplaceLineEndings(), () => $"{s}.ReplaceLineEndings()");
            Diff.Same(() => s.Str.ReplaceLineEndings(nl), () => s.View.ReplaceLineEndings(nl), () => $"{s}.ReplaceLineEndings({Slice.Escape(nl)})");
        }, iter: 2000);
#endif
        await Assert.That(new Stringlet("a\r\nb\rc\nd\u2028e").ReplaceLineEndings("|").ToString()).IsEqualTo("a|b|c|d|e");
        await Assert.That(() => ((Stringlet)"a").ReplaceLineEndings((string)null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task ConcatenationOperators()
    {
        Stringlet a = new("xxhello", 2, 5);
        Stringlet r = a + " world";
        await Assert.That(r.ToString()).IsEqualTo("hello world");
        await Assert.That(("<" + a).ToString()).IsEqualTo("<hello");
        await Assert.That((a + a).ToString()).IsEqualTo("hellohello");
        await Assert.That((default(Stringlet) + default(Stringlet)).ToString()).IsEqualTo(string.Concat((string?)null, (string?)null));
        await Assert.That((default(Stringlet) + default(Stringlet)).IsNull).IsFalse();
        await Assert.That((a + (string?)null).ToString()).IsEqualTo("hello");
    }

    [Test]
    public async Task ToStringWithCasingOfMixedTextMatchesString()
    {
        // ASCII text of either case and non-letters, with a non-ASCII character (or none) at each position, so the
        // four-character steps of the .NET Framework path see it in every lane, before and after the first change.
        string[] others = { "", "\u00E9", "\u00C9", "\u0131", "\u00DF", "\u0130", "\uD83D\uDE00" };
        var random = new Random(11);
        const string ascii = "abcxyzABCXYZ09 @[`{~";
        for (int length = 1; length <= 40; length++)
        {
            for (int round = 0; round < 6; round++)
            {
                var chars = new char[length];
                for (int k = 0; k < length; k++) chars[k] = ascii[random.Next(ascii.Length)];
                string text = new string(chars);
                foreach (string other in others)
                {
                    string mixed = text.Insert(random.Next(length + 1), other);
                    var view = new Stringlet("<" + mixed + ">", 1, mixed.Length);
                    await Assert.That(view.ToString(Casing.UpperInvariant)).IsEqualTo(mixed.ToUpperInvariant()).Because(mixed);
                    await Assert.That(view.ToString(Casing.LowerInvariant)).IsEqualTo(mixed.ToLowerInvariant()).Because(mixed);
                    await Assert.That(view.ToString(Casing.UpperAscii)).IsEqualTo(AsciiCase(mixed, upper: true)).Because(mixed);
                    await Assert.That(view.ToString(Casing.LowerAscii)).IsEqualTo(AsciiCase(mixed, upper: false)).Because(mixed);
                }
            }
        }

        static string AsciiCase(string text, bool upper)
        {
            var result = text.ToCharArray();
            for (int k = 0; k < result.Length; k++)
            {
                char c = result[k];
                if (upper ? c is >= 'a' and <= 'z' : c is >= 'A' and <= 'Z') result[k] = (char)(c ^ 0x20);
            }
            return new string(result);
        }
    }

    [Test]
    public async Task InvariantCasingOfShortAndLongTextMatchesString()
    {
        // Both sides of the short invariant path (32 characters on .NET 8): ASCII of either case and non-letters, with
        // a non-ASCII character (or none) at each position, before and after the first letter to change.
        string[] others = { "", "\u00E9", "\u00C9", "\u0131", "\u00DF", "\u00FF", "\u0130", "\uD83D\uDE00" };
        var random = new Random(7);
        const string ascii = "abcxyzABCXYZ09 @[`{~";
        for (int length = 1; length <= 40; length++)
        {
            for (int round = 0; round < 6; round++)
            {
                var chars = new char[length];
                for (int k = 0; k < length; k++) chars[k] = ascii[random.Next(ascii.Length)];
                string text = new string(chars);
                foreach (string other in others)
                {
                    int at = random.Next(length + 1);
                    string mixed = text.Insert(at, other);
                    var view = new Stringlet("<" + mixed + ">", 1, mixed.Length);
                    await Assert.That(view.ToUpperInvariant().ToString()).IsEqualTo(mixed.ToUpperInvariant()).Because(mixed);
                    await Assert.That(view.ToLowerInvariant().ToString()).IsEqualTo(mixed.ToLowerInvariant()).Because(mixed);
                }
            }
        }
    }

    [Test]
    public async Task InvariantCasingOfLatin1CharactersMatchesString()
    {
        // Each of U+0080..U+00FF alone, among ASCII, and next to a character past Latin-1, in both directions.
        for (int c = 0x80; c <= 0xFF; c++)
        {
            string one = ((char)c).ToString();
            foreach (string text in new[] { one, "ab" + one + "CD", "AB" + one + "cd", "xyz" + one, one + "\u0101Q", "123" + one + "4" })
            {
                var view = new Stringlet("<" + text + ">", 1, text.Length);
                await Assert.That(view.ToUpperInvariant().ToString()).IsEqualTo(text.ToUpperInvariant()).Because($"U+{c:X4} in {text}");
                await Assert.That(view.ToLowerInvariant().ToString()).IsEqualTo(text.ToLowerInvariant()).Because($"U+{c:X4} in {text}");
            }
        }
    }

    /// <summary>
    /// .NET Framework replaces a character four at a time with bit arithmetic: pairs of characters that differ in one bit, or
    /// in the bits a carry could cross, in every arrangement of four plus a tail.
    /// </summary>
    [Test]
    public void ReplaceCharMatchesStringForEveryArrangement()
    {
        char[] chars = { '\0', '\u0001', ' ', '\u7FFF', '\u8000', '\u8001', '\uFFFE', '\uFFFF' };
        foreach (char oldChar in chars)
        {
            foreach (char newChar in chars)
            {
                foreach (char other in chars)
                {
                    for (int matches = 0; matches < 64; matches++)
                    {
                        // Six characters, each oldChar or other, between two characters outside the view.
                        string text = new(Enumerable.Range(0, 6).Select(i => (matches >> i & 1) != 0 ? oldChar : other).ToArray());
                        for (int length = 1; length <= 6; length++)
                        {
                            string expected = text.Substring(0, length).Replace(oldChar, newChar);
                            string actual = new Stringlet(oldChar + text + oldChar, 1, length).Replace(oldChar, newChar).ToString();
                            if (!string.Equals(actual, expected, StringComparison.Ordinal))
                            {
                                throw new InvalidOperationException($"{Slice.Escape(text.Substring(0, length))}: {(int)oldChar:X4} to {(int)newChar:X4} gave {Slice.Escape(actual)}");
                            }
                        }
                    }
                }
            }
        }
    }

    [Test]
    public async Task ReplaceLineEndings_OneEndingAtAnyPosition()
    {
        // Short text is searched another way than long text, eight characters at a time.
        foreach (int length in new[] { 0, 1, 7, 8, 9, 15, 16, 17, 31, 32, 33, 40 })
        {
            string plain = new('x', length);
            await Assert.That(new Stringlet("\n" + plain + "\n", 1, length).ReplaceLineEndings("|").ToString()).IsEqualTo(plain);
            foreach (string ending in new[] { "\n", "\r", "\r\n", "\f", "\u0085", "\u2028", "\u2029" })
            {
                for (int at = 0; at + ending.Length <= length; at++)
                {
                    string before = plain.Substring(0, at), after = plain.Substring(at + ending.Length), text = before + ending + after;
                    var view = new Stringlet("\n" + text + "\n", 1, length);
                    foreach (string replacement in new[] { "\n", "\r\n", "|", "" })
                    {
                        await Assert.That(view.ReplaceLineEndings(replacement).ToString()).IsEqualTo(before + replacement + after);
                    }
                }
            }
        }
    }

    [Test]
    public async Task Concat_AnyPairOfShortLengths_MatchesString()
    {
        // Short texts are copied another way than long ones, with loads and stores that overlap.
        const string Letters = "abcdefghijklmnopqrstuvwxyz";
        for (int first = 0; first <= 19; first++)
        {
            for (int second = 0; second <= 19; second++)
            {
                string joined = Letters.Substring(1, first) + Letters.Substring(3, second);
                await Assert.That(Stringlet.Concat(new Stringlet(Letters, 1, first), new Stringlet(Letters, 3, second)).ToString()).IsEqualTo(joined);
            }
        }
    }

    [Test]
    public async Task Insert_ShortTextsAtAnyPosition_MatchesString()
    {
        // As Concat: parts of up to 16 characters are copied another way than long ones.
        const string Letters = "abcdefghijklmnopqrstuvwxyz0123456789";
        foreach (int length in new[] { 0, 1, 2, 5, 15, 16, 17, 31, 32, 33 })
        {
            string text = Letters.Substring(1, length);
            foreach (int count in new[] { 0, 1, 2, 3, 4, 7, 8, 9, 15, 16, 17 })
            {
                string value = Letters.Substring(3, count);
                for (int at = 0; at <= length; at++)
                {
                    await Assert.That(new Stringlet(Letters, 1, length).Insert(at, new Stringlet(Letters, 3, count)).ToString()).IsEqualTo(text.Insert(at, value));
                }
            }
        }
    }

    [Test]
    public async Task Pad_ShortAndLongTexts_MatchesString()
    {
        // As Concat: a text of up to 16 characters is copied another way than a long one.
        const string Letters = "abcdefghijklmnopqrstuvwxyz0123456789";
        for (int length = 0; length <= 33; length++)
        {
            string text = Letters.Substring(1, length);
            var view = new Stringlet(Letters, 1, length);
            foreach (int by in new[] { 0, 1, 2, 7, 8, 9, 40 })
            {
                await Assert.That(view.PadRight(length + by, '.').ToString()).IsEqualTo(text.PadRight(length + by, '.'));
                await Assert.That(view.PadLeft(length + by, '.').ToString()).IsEqualTo(text.PadLeft(length + by, '.'));
            }
        }
    }

    [Test]
    public async Task ReplaceChar_FirstMatchAtAnyPosition_MatchesString()
    {
        // On both sides of the length from which the text before the first match is copied by itself.
        foreach (int length in new[] { 1, 7, 8, 9, 31, 64, 65, 66, 67, 130, 300 })
        {
            foreach (int first in new[] { 0, 1, 6, 7, 8, 63, 64, 65, 66, length - 1 })
            {
                if (first >= length) continue;
                foreach (int step in new[] { 1, 3, 1000 })
                {
                    char[] chars = new string('x', length).ToCharArray();
                    for (int i = first; i < length; i += step) chars[i] = ' ';
                    string text = new(chars);
                    var view = new Stringlet(" " + text + " ", 1, length);
                    await Assert.That(view.Replace(' ', '_').ToString()).IsEqualTo(text.Replace(' ', '_'));
                }
            }
        }
    }
}
