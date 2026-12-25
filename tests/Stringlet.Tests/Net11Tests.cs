using System.Globalization;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets.Tests;

/// <summary>Members added to System.String in .NET 11 (spec: ".NET 11 instance additions").</summary>
public class Net11Tests
{
    private static Gen<(Slice s, string n, int a, int b, StringComparison c)> Cases =>
        Inputs.Slice.SelectMany(s => Gen.Select(Inputs.NeedleFor(s), Inputs.Index, Inputs.Index, Inputs.Comparison)
            .Select(t => (s, t.Item1, t.Item2, t.Item3, t.Item4)));

#if NET11_0_OR_GREATER && !STRINGLET_NETSTANDARD
    [Test]
    public async Task CharWithComparisonMatchesString()
    {
        Cases.Sample(t =>
        {
            (Slice s, string n, int a, int b, StringComparison c) = t;
            char ch = n.Length > 0 ? n[0] : 'I';
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.IndexOf(ch, a, c), () => s.View.IndexOf(ch, a, c), () => $"{s}.IndexOf('{ch}', {a}, {c})");
                Diff.Same(() => s.Str.IndexOf(ch, a, b, c), () => s.View.IndexOf(ch, a, b, c), () => $"{s}.IndexOf('{ch}', {a}, {b}, {c})");
                Diff.Same(() => s.Str.LastIndexOf(ch, c), () => s.View.LastIndexOf(ch, c), () => $"{s}.LastIndexOf('{ch}', {c})");
                Diff.Same(() => s.Str.LastIndexOf(ch, a, c), () => s.View.LastIndexOf(ch, a, c), () => $"{s}.LastIndexOf('{ch}', {a}, {c})");
                Diff.Same(() => s.Str.LastIndexOf(ch, a, b, c), () => s.View.LastIndexOf(ch, a, b, c), () => $"{s}.LastIndexOf('{ch}', {a}, {b}, {c})");
                Diff.Same(() => s.Str.StartsWith(ch, c), () => s.View.StartsWith(ch, c), () => $"{s}.StartsWith('{ch}', {c})");
                Diff.Same(() => s.Str.EndsWith(ch, c), () => s.View.EndsWith(ch, c), () => $"{s}.EndsWith('{ch}', {c})");
            });
        }, iter: 800);
        await Task.CompletedTask;
    }

    private static readonly Gen<Rune> Runes = Gen.OneOf(
        Gen.Char[Inputs.Alphabet].Where(c => !char.IsSurrogate(c)).Select(c => new Rune(c)),
        Gen.Const(new Rune(0x1F600)),
        Gen.Const(new Rune(0x10400)),
        Gen.Const(new Rune(0x10428)));

    private static readonly Gen<Slice> RuneSlices =
        Gen.Select(Inputs.Text, Gen.String[Gen.OneOf(Gen.Char["aA\u0130\uD83D\uDE00\uD801\uDC00\uD801\uDC28"]), 0, 12], Inputs.Text)
            .Select((pre, mid, post) => new Slice(pre + mid + post, pre.Length, mid.Length));

    [Test]
    public async Task RuneOverloadsMatchString()
    {
        Gen.Select(RuneSlices, Runes, Runes, Inputs.Index, Inputs.Index, Inputs.Comparison).Sample(t =>
        {
            (Slice s, Rune r, Rune r2, int a, int b, StringComparison c) = t;
            Diff.InCultures(() =>
            {
                Diff.Same(() => s.Str.Contains(r), () => s.View.Contains(r), () => $"{s}.Contains({r})");
                Diff.Same(() => s.Str.Contains(r, c), () => s.View.Contains(r, c), () => $"{s}.Contains({r}, {c})");
                Diff.Same(() => s.Str.IndexOf(r), () => s.View.IndexOf(r), () => $"{s}.IndexOf({r})");
                Diff.Same(() => s.Str.IndexOf(r, a), () => s.View.IndexOf(r, a), () => $"{s}.IndexOf({r}, {a})");
                Diff.Same(() => s.Str.IndexOf(r, a, b), () => s.View.IndexOf(r, a, b), () => $"{s}.IndexOf({r}, {a}, {b})");
                Diff.Same(() => s.Str.IndexOf(r, a, b, c), () => s.View.IndexOf(r, a, b, c), () => $"{s}.IndexOf({r}, {a}, {b}, {c})");
                Diff.Same(() => s.Str.LastIndexOf(r), () => s.View.LastIndexOf(r), () => $"{s}.LastIndexOf({r})");
                Diff.Same(() => s.Str.LastIndexOf(r, a), () => s.View.LastIndexOf(r, a), () => $"{s}.LastIndexOf({r}, {a})");
                Diff.Same(() => s.Str.LastIndexOf(r, a, b, c), () => s.View.LastIndexOf(r, a, b, c), () => $"{s}.LastIndexOf({r}, {a}, {b}, {c})");
                Diff.Same(() => s.Str.StartsWith(r), () => s.View.StartsWith(r), () => $"{s}.StartsWith({r})");
                Diff.Same(() => s.Str.StartsWith(r, c), () => s.View.StartsWith(r, c), () => $"{s}.StartsWith({r}, {c})");
                Diff.Same(() => s.Str.EndsWith(r), () => s.View.EndsWith(r), () => $"{s}.EndsWith({r})");
                Diff.Same(() => s.Str.EndsWith(r, c), () => s.View.EndsWith(r, c), () => $"{s}.EndsWith({r}, {c})");
            });
            Diff.Same(() => s.Str.Replace(r, r2), () => s.View.Replace(r, r2), () => $"{s}.Replace({r}, {r2})");
            Diff.Same(() => s.Str.Split(r, (StringSplitOptions)(a & 3)), () => s.View.Split(r, (StringSplitOptions)(a & 3)), () => $"{s}.Split({r}, {a & 3})");
            Diff.Same(() => s.Str.Split(r, b, StringSplitOptions.None), () => s.View.Split(r, b, StringSplitOptions.None), () => $"{s}.Split({r}, {b})");
            Diff.Same(() => s.Str.Trim(r), () => s.View.Trim(r), () => $"{s}.Trim({r})");
            Diff.Same(() => s.Str.TrimStart(r), () => s.View.TrimStart(r), () => $"{s}.TrimStart({r})");
            Diff.Same(() => s.Str.TrimEnd(r), () => s.View.TrimEnd(r), () => $"{s}.TrimEnd({r})");
        }, iter: 2000);
        await Task.CompletedTask;
    }

    [Test]
    public async Task OrdinalCasingMatchesString()
    {
        Gen.OneOf(Inputs.Slice, RuneSlices).Sample(s =>
        {
            Diff.Same(() => s.Str.ToUpperOrdinal(), () => s.View.ToUpperOrdinal(), () => $"{s}.ToUpperOrdinal()");
            Diff.Same(() => s.Str.ToLowerOrdinal(), () => s.View.ToLowerOrdinal(), () => $"{s}.ToLowerOrdinal()");
        }, iter: 3000);
        Stringlet ascii = new("xxABCxx", 2, 3);
        await Assert.That(ReferenceEquals(ascii.ToUpperOrdinal().OriginalString, ascii.OriginalString)).IsTrue();
    }

    [Test]
    public async Task OrdinalCasingTableMatchesRuntimeForEveryCharacter()
    {
        // The table is what targets older than .NET 11 use; it must reproduce .NET 11. In ICU mode the runtime takes its
        // casing from the OS's ICU, so .NET 11 itself differs between machines on characters that only newer Unicode
        // versions give a case mapping (e.g. U+019B -> U+A7DC in Unicode 16). Those may differ, in either direction:
        // one side maps the character and the other leaves it unchanged. Any other difference fails.
        var mismatches = new System.Collections.Generic.List<string>();
        int unicodeVersionGap = 0;
        void Check(int value, int table, int runtime, string direction)
        {
            if (table == runtime) return;
            if (table == value || runtime == value) unicodeVersionGap++;
            else mismatches.Add($"{direction} U+{value:X4}: table U+{table:X4}, runtime U+{runtime:X4}");
        }
        for (int c = 0; c <= 0xFFFF; c++)
        {
            Check(c, OrdinalCasing.TableMap((char)c, true), char.ToUpperOrdinal((char)c), "upper");
            Check(c, OrdinalCasing.TableMap((char)c, false), char.ToLowerOrdinal((char)c), "lower");
        }
        for (int v = 0x10000; v <= 0x10FFFF; v++)
        {
            Check(v, OrdinalCasing.MapSupplementary(v, true), Rune.ToUpperOrdinal(new Rune(v)).Value, "upper");
            Check(v, OrdinalCasing.MapSupplementary(v, false), Rune.ToLowerOrdinal(new Rune(v)).Value, "lower");
        }
        await Assert.That(mismatches).IsEmpty();
        if (unicodeVersionGap > 0) return; // The comparison below would hit the same characters.

        Gen.OneOf(Inputs.Slice, RuneSlices).Sample(s =>
        {
            foreach (bool up in new[] { true, false })
            {
                char[] dest = new char[s.Length];
                OrdinalCasing.ChangeWithTable(s.Str.AsSpan(), dest, up);
                string expected = up ? s.Str.ToUpperOrdinal() : s.Str.ToLowerOrdinal();
                if (new string(dest) != expected) throw new DiffException($"table casing ({(up ? "upper" : "lower")}) differs for {s}");
            }
        }, iter: 3000);
    }
#endif

    [Test]
    public async Task AvailableOnEveryTarget()
    {
        Stringlet s = new("[Straße ıi İI Kelvin\u212A]", 1, 20);
        await Assert.That(s.IndexOf('S', 0, StringComparison.Ordinal)).IsEqualTo(0);
        await Assert.That(s.IndexOf('s', 1, StringComparison.OrdinalIgnoreCase)).IsEqualTo(-1);
        await Assert.That(s.IndexOf('T', 0, 3, StringComparison.OrdinalIgnoreCase)).IsEqualTo(1);
        await Assert.That(s.LastIndexOf('i', StringComparison.OrdinalIgnoreCase)).IsEqualTo(17);
        await Assert.That(s.StartsWith('s', StringComparison.OrdinalIgnoreCase)).IsTrue();
        await Assert.That(s.EndsWith('\u212A', StringComparison.OrdinalIgnoreCase)).IsTrue();
        await Assert.That(s.ToUpperOrdinal().ToString()).IsEqualTo("STRAßE ıI İI KELVIN\u212A");
        await Assert.That(s.ToLowerOrdinal().ToString()).IsEqualTo("straße ıi İi kelvin\u212A");
        await Assert.That(() => s.IndexOf('x', 0, (StringComparison)9)).Throws<ArgumentException>();
        await Assert.That(() => s.LastIndexOf('x', 30, StringComparison.Ordinal)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(default(Stringlet).LastIndexOf('x', 5, StringComparison.Ordinal)).IsEqualTo(-1);
    }

    [Test]
    public async Task OrdinalCasingOfShortAndLongTextMatchesTheTable()
    {
        // Both sides of every block size and threshold, with none, one or two non-ASCII runs at random positions. The expected
        // text is made one character at a time, so it doesn't go through the block conversions.
        string[] others = { "", "\u00E9", "\u00C9", "\u0131", "\u00DF", "\u00FF", "\u0130", "\u01C5", "\uD801\uDC28", "\u03B1\u03A9\u0436\u0416", "\uD801", "\uDC28" };
        var random = new Random(11);
        const string ascii = "abcxyzABCXYZ09 @[`{~";
        for (int length = 1; length <= 150; length += length < 40 ? 1 : 7)
        {
            for (int round = 0; round < 8; round++)
            {
                var chars = new char[length];
                for (int k = 0; k < length; k++) chars[k] = ascii[random.Next(ascii.Length)];
                foreach (string other in others)
                {
                    string text = new string(chars).Insert(random.Next(length + 1), other);
                    if (round % 2 == 1) text = text.Insert(random.Next(length + 1), other);
                    var view = new Stringlet("<" + text + ">", 1, text.Length);
                    foreach (bool up in new[] { true, false })
                    {
                        var expected = new char[text.Length];
                        for (int k = 0; k < text.Length; k++)
                        {
                            if (k + 1 < text.Length && char.IsSurrogatePair(text[k], text[k + 1]))
                            {
                                char.ConvertFromUtf32(OrdinalCasing.MapSupplementary(char.ConvertToUtf32(text[k], text[k + 1]), up)).CopyTo(0, expected, k, 2);
                                k++;
                            }
                            else expected[k] = up ? OrdinalCasing.ToUpper(text[k]) : OrdinalCasing.ToLower(text[k]);
                        }
                        string actual = (up ? view.ToUpperOrdinal() : view.ToLowerOrdinal()).ToString();
                        await Assert.That(actual).IsEqualTo(new string(expected)).Because($"{text} {(up ? "upper" : "lower")}");
                    }
                }
            }
        }
    }
}
