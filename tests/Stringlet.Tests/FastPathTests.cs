using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

/// <summary>
/// Fast paths added for performance parity (OpenSpec change perf-parity-round-1) give the same results as the
/// general paths they shortcut, on random input that mixes ASCII runs, other scripts and surrogates.
/// </summary>
public class FastPathTests
{
    /// <summary>ASCII runs, Latin-1, Greek, Cyrillic, Turkish i, Kelvin, a valid surrogate pair and lone surrogates.</summary>
    internal static readonly Gen<string> MixedText =
        Gen.String[Gen.OneOf(
            Gen.Char['\0', '\x7F'],
            Gen.Char["aZ09 éÉßÿĞğİıΣσςЖжKk\u212A"],
            Gen.Const('\uD801'), Gen.Const('\uDC28'), Gen.Const('\uDC00')), 0, 300];

    /// <summary>The table loop as it was before the ASCII fast path: one table lookup per character.</summary>
    private static string TableReference(string text, bool toUpper)
    {
        var dest = new char[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                int v = OrdinalCasing.MapSupplementary(char.ConvertToUtf32(c, text[i + 1]), toUpper) - 0x10000;
                dest[i] = (char)(0xD800 + (v >> 10));
                dest[i + 1] = (char)(0xDC00 + (v & 0x3FF));
                i++;
            }
            else
            {
                dest[i] = OrdinalCasing.TableMap(c, toUpper);
            }
        }
        return new string(dest);
    }

    [Test]
    public async Task OrdinalCasingTableMatchesOneLookupPerCharacter()
    {
        MixedText.Sample(text =>
        {
            foreach (bool up in new[] { true, false })
            {
                var dest = new char[text.Length];
                OrdinalCasing.ChangeWithTable(text.AsSpan(), dest, up);
                if (new string(dest) != TableReference(text, up)) throw new DiffException($"ordinal casing ({(up ? "upper" : "lower")}) differs for \"{text}\"");
            }
        }, iter: 2000);
        await Task.CompletedTask;
    }

    private static readonly CultureInfo[] Cultures =
        [CultureInfo.InvariantCulture, TestCultures.Get("en-US"), TestCultures.Get("tr-TR"), TestCultures.Get("el-GR")];

    /// <summary>Text with emoji and other surrogate pairs that no culture changes, plus a little ASCII.</summary>
    private static readonly Gen<string> SurrogateText =
        Gen.OneOf(Gen.Const("\uD83D\uDE00"), Gen.Const("\uD834\uDD1E"), Gen.Const("AB1 "), Gen.Const("ab1 "), Gen.Const("\uD801\uDC28"))
            .Array[0, 20].Select(parts => string.Concat(parts));

    /// <summary>ASCII only, with the Turkish I and i: text the ASCII casing path handles.</summary>
    private static readonly Gen<string> AsciiLetters = Gen.String[Gen.Char["iIaAzZ1 ~"], 0, 40];

    [Test]
    public async Task CultureCasingMatchesStringAndKeepsUnchangedViews()
    {
        Gen.Select(Gen.OneOf(MixedText, SurrogateText, AsciiLetters), Gen.Int[0, Cultures.Length - 1], Gen.Bool).Sample((text, ci, up) =>
        {
            CultureInfo culture = Cultures[ci];
            var view = new Stringlet("<" + text + ">", 1, text.Length);
            Stringlet result = up ? view.ToUpper(culture) : view.ToLower(culture);
            string expected = up ? text.ToUpper(culture) : text.ToLower(culture);
            if (result.ToString() != expected) throw new DiffException($"{(up ? "ToUpper" : "ToLower")}({culture.Name}) differs for \"{text}\"");
            bool same = ReferenceEquals(result.OriginalString, view.OriginalString) && result.Start == view.Start;
            if (same != (expected == text)) throw new DiffException($"{(up ? "ToUpper" : "ToLower")}({culture.Name}) of \"{text}\" should {(expected == text ? "" : "not ")}return the same view");
        }, iter: 2000);
        await Task.CompletedTask;
    }

    [Test]
    public async Task NormalizationKeepsAsciiViews()
    {
        var view = new Stringlet("é<plain ascii text>é", 2, 16);
        foreach (NormalizationForm form in new[] { NormalizationForm.FormC, NormalizationForm.FormD, NormalizationForm.FormKC, NormalizationForm.FormKD })
        {
            await Assert.That(view.IsNormalized(form)).IsTrue();
            Stringlet normalized = view.Normalize(form);
            await Assert.That(ReferenceEquals(normalized.OriginalString, view.OriginalString) && normalized.Start == view.Start).IsTrue();
        }
        var decomposed = new Stringlet("<e\u0301>", 1, 2);
        // In invariant mode the runtime takes any text for normalized.
        await Assert.That(decomposed.IsNormalized()).IsEqualTo(TestCultures.InvariantMode && "e\u0301".IsNormalized());
        await Assert.That(decomposed.Normalize().ToString()).IsEqualTo(TestCultures.InvariantMode ? "e\u0301".Normalize() : "\u00E9");
    }

#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
    [Test]
    public async Task WhiteSpaceSetIsExactlyCharIsWhiteSpace()
    {
        var expected = new System.Text.StringBuilder();
        for (int c = 0; c <= char.MaxValue; c++)
        {
            if (char.IsWhiteSpace((char)c)) expected.Append((char)c);
        }
        await Assert.That(Stringlet.WhiteSpaceChars).IsEqualTo(expected.ToString());
    }
#endif

    /// <summary>One other character at each position of white space, up to lengths searched in vectors.</summary>
    [Test]
    public void IsNullOrWhiteSpaceOfEveryLengthMatchesString()
    {
        foreach (char space in " \t\r\u0085\u3000")
        {
            for (int length = 0; length <= 40; length++)
            {
                foreach (char other in " \n\u001Fx\u0084\u00A0\u200B\u2028\uFFFF")
                {
                    for (int at = 0; at < Math.Max(length, 1); at++)
                    {
                        char[] characters = new string(space, length).ToCharArray();
                        if (length > 0) characters[at] = other;
                        string text = new(characters);
                        if (Stringlet.IsNullOrWhiteSpace(new Stringlet("x" + text + "x", 1, length)) != string.IsNullOrWhiteSpace(text)) throw new DiffException($"{Slice.Escape(text)}");
                    }
                }
            }
        }
    }

    [Test]
    public async Task IsNullOrWhiteSpaceMatchesStringOnEveryCharacter()
    {
        for (int c = 0; c <= char.MaxValue; c++)
        {
            string text = "  " + (char)c + " ";
            var view = new Stringlet("x" + text + "x", 1, text.Length);
            if (Stringlet.IsNullOrWhiteSpace(view) != string.IsNullOrWhiteSpace(text))
            {
                await Assert.That(c).IsEqualTo(-1); // report the first character that differs
            }
        }
    }

    /// <summary>
    /// The members that call <see cref="string"/>'s offset-and-length overloads on .NET Framework give what the same call
    /// gives on the substring, for views that start and end inside their string.
    /// </summary>
    [Test]
    public async Task OffsetOverloadsMatchTheSubstring()
    {
        Gen.Select(MixedText, Gen.Int[0, 300], Gen.Int[0, 300], Gen.Char["aé\uD801\uDC28 \r\n"])
            .Sample((text, a, b, c) =>
        {
            int start = Math.Min(a, text.Length), length = Math.Min(b, text.Length - start);
            var view = new Stringlet(text, start, length);
            string sub = text.Substring(start, length);
            char[] any = { c, '\u00E9' };
            Check(view.IndexOf(c) == sub.IndexOf(c), "IndexOf", sub, c);
            Check(view.LastIndexOf(c) == sub.LastIndexOf(c), "LastIndexOf", sub, c);
            Check(view.Contains(c) == (sub.IndexOf(c) >= 0), "Contains", sub, c);
            Check(view.IndexOfAny(any) == sub.IndexOfAny(any), "IndexOfAny", sub, c);
            Check(view.LastIndexOfAny(any) == sub.LastIndexOfAny(any), "LastIndexOfAny", sub, c);
            Check(view.Before(c).ToString() == (sub.IndexOf(c) is int f && f >= 0 ? sub.Substring(0, f) : sub), "Before", sub, c);
            Check(view.BeforeLast(c).ToString() == (sub.LastIndexOf(c) is int l && l >= 0 ? sub.Substring(0, l) : sub), "BeforeLast", sub, c);
            Check(new string(view.ToCharArray()) == sub, "ToCharArray", sub, c);
            Check(view.GetUtf8ByteCount() == Encoding.UTF8.GetByteCount(sub), "GetUtf8ByteCount", sub, c);
            Check(view.ToUtf8Bytes().AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(sub)), "ToUtf8Bytes", sub, c);
            foreach (int cut in new[] { 0, 1, length / 2, length })
            {
                int n = Math.Min(cut, length);
                var head = new Stringlet(text, start, n);
                var tail = new Stringlet(text, start + length - n, n);
                var other = new Stringlet("<" + sub.Substring(0, n) + ">", 1, n);
                Check(view.StartsWith(other, StringComparison.Ordinal), "StartsWith", sub, c);
                Check(view.EndsWith(new Stringlet("<" + sub.Substring(length - n) + ">", 1, n), StringComparison.Ordinal), "EndsWith", sub, c);
                Check(view.RemovePrefix(other).ToString() == sub.Substring(n), "RemovePrefix", sub, c);
                Check(head.Equals(other) && head.Equals(sub.Substring(0, n)), "Equals", sub, c);
                Check(Math.Sign(Stringlet.CompareOrdinal(head, tail)) == Math.Sign(string.CompareOrdinal(sub.Substring(0, n), sub.Substring(length - n))), "CompareOrdinal", sub, c);
                Check(Math.Sign(Stringlet.CompareOrdinal(view, head)) == Math.Sign(string.CompareOrdinal(sub, sub.Substring(0, n))), "CompareOrdinal (prefix)", sub, c);
            }
            string withBreaks = sub.Replace(' ', '\n');
            var lines = new List<string>();
            foreach (Stringlet line in new Stringlet("x" + withBreaks + "x", 1, withBreaks.Length).EnumerateLines()) lines.Add(line.ToString());
            var expected = new List<string>();
            int from = 0;
            for (int i = 0; i < withBreaks.Length; i++)
            {
                // The breaks MemoryExtensions.EnumerateLines recognizes: CR, LF, CRLF, FF, NEL, LS, PS.
                if ("\r\n\f\u0085\u2028\u2029".IndexOf(withBreaks[i]) < 0) continue;
                expected.Add(withBreaks.Substring(from, i - from));
                if (withBreaks[i] == '\r' && i + 1 < withBreaks.Length && withBreaks[i + 1] == '\n') i++;
                from = i + 1;
            }
            expected.Add(withBreaks.Substring(from));
            Check(lines.SequenceEqual(expected), "EnumerateLines", sub, c);
        }, iter: 3000);
        await Task.CompletedTask;

        static void Check(bool ok, string member, string text, char c)
        {
            if (!ok) throw new DiffException($"{member} differs for \"{text}\" and '{c}'");
        }
    }
}
