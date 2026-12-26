using System.Collections.Generic;
using CsCheck;

namespace Stringlets.Tests;

/// <summary>Between, TryBetween and EnumerateBetween (spec: delimiter-search).</summary>
public class DelimiterSearchTests
{
    private static bool SameView(Stringlet a, Stringlet b) =>
        ReferenceEquals(a.OriginalString, b.OriginalString) && a.Start == b.Start && a.Length == b.Length;

    private static async Task IsEmptyAtEnd(Stringlet result, Stringlet input)
    {
        await Assert.That(result.IsNull).IsFalse();
        await Assert.That(result.Length).IsEqualTo(0);
        await Assert.That(ReferenceEquals(result.OriginalString, input.OriginalString) && result.Start == input.Start + input.Length).IsTrue();
    }

    // ---- Between ----

    [Test]
    public async Task WordsBetweenTwoMarkers()
    {
        string source = "The quick brown fox jumped";
        Stringlet s = source;
        Stringlet result = s.Between("quick ", "ed");
        await Assert.That(result == "brown fox jump").IsTrue();
        await Assert.That(ReferenceEquals(result.OriginalString, source)).IsTrue();
    }

    [Test]
    public async Task CharactersAndEdgeCases()
    {
        await Assert.That(new Stringlet("a[b]c").Between('[', ']') == "b").IsTrue();
        await Assert.That(new Stringlet("xax").Between("x", "x") == "a").IsTrue();
        await Assert.That(new Stringlet("[a[b]c]").Between('[', ']') == "a[b").IsTrue();
        Stringlet adjacent = new Stringlet("()").Between('(', ')');
        await Assert.That(adjacent.IsNull).IsFalse();
        await Assert.That(adjacent.Length == 0 && adjacent.Start == 1).IsTrue();
    }

    [Test]
    public async Task MissingDelimiter()
    {
        Stringlet none = new Stringlet("<<no markers here>>", 2, 15);
        await IsEmptyAtEnd(none.Between("[", "]"), none);
        Stringlet open = "[open";
        await IsEmptyAtEnd(open.Between('[', ']'), open);
        Stringlet reversed = "]x[";
        await IsEmptyAtEnd(reversed.Between('[', ']'), reversed);
        await IsEmptyAtEnd(reversed.Between("[", "]"), reversed);
    }

    [Test]
    public async Task TryBetweenResults()
    {
        Stringlet kv = "key=\"value\"";
        await Assert.That(kv.TryBetween('"', '"', out var value)).IsTrue();
        await Assert.That(value == "value").IsTrue();

        Stringlet plain = "key=value";
        await Assert.That(plain.TryBetween('"', '"', out var missing)).IsFalse();
        await IsEmptyAtEnd(missing, plain);

        await Assert.That(new Stringlet("()").TryBetween('(', ')', out var inner)).IsTrue();
        await Assert.That(inner.Length).IsEqualTo(0);
    }

    [Test]
    public async Task EmptyDelimiters()
    {
        Stringlet s = "key=value";
        await Assert.That(s.TryBetween("", "=", out var key)).IsTrue();
        await Assert.That(key == "key").IsTrue();
        await Assert.That(s.TryBetween("=", "", out var rest)).IsTrue();
        await Assert.That(rest.Length == 0 && rest.Start == 4).IsTrue();
    }

    [Test]
    public async Task IgnoringCase()
    {
        Stringlet s = "<B>bold</b>";
        await Assert.That(s.Between("<b>", "</b>", StringComparison.OrdinalIgnoreCase) == "bold").IsTrue();
        await IsEmptyAtEnd(s.Between("<b>", "</b>"), s);
    }

    // ---- EnumerateBetween ----

    private static List<string> All(BetweenEnumerable e)
    {
        var list = new List<string>();
        foreach (Stringlet s in e) list.Add(s.ToString());
        return list;
    }

    [Test]
    public async Task EveryMatch()
    {
        await Assert.That(All(new Stringlet("<a><b><c>").EnumerateBetween('<', '>'))).IsEquivalentTo(new[] { "a", "b", "c" });
        await Assert.That(All(new Stringlet("[a] [b").EnumerateBetween('[', ']'))).IsEquivalentTo(new[] { "a" });
        await Assert.That(All(new Stringlet("x(1)y(2)z").EnumerateBetween("(", ")"))).IsEquivalentTo(new[] { "1", "2" });
        await Assert.That(All(new Stringlet("<A>x<a>y").EnumerateBetween("<a>", "<A>", StringComparison.OrdinalIgnoreCase))).IsEquivalentTo(new[] { "x" });
    }

    [Test]
    public async Task Linq()
    {
        List<string> list = new Stringlet("<a><b>").EnumerateBetween('<', '>').Select(s => s.ToString()).ToList();
        await Assert.That(list).IsEquivalentTo(new[] { "a", "b" });
    }

    // ---- Arguments ----

    [Test]
    public async Task ArgumentErrors()
    {
        Stringlet s = "a(b)";
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.Between(default(Stringlet), ")")).ParamName).IsEqualTo("left");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.Between("(", default(Stringlet))).ParamName).IsEqualTo("right");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.TryBetween(default, ")", out _)).ParamName).IsEqualTo("left");
        await Assert.That(Assert.Throws<ArgumentException>(() => s.TryBetween("(", ")", StringComparison.CurrentCulture, out _)).ParamName).IsEqualTo("comparisonType");
        await Assert.That(Assert.Throws<ArgumentException>(() => s.Between("(", ")", (StringComparison)42)).ParamName).IsEqualTo("comparisonType");
        // Thrown at the call, not when enumerated.
        await Assert.That(Assert.Throws<ArgumentException>(() => new Stringlet("abc").EnumerateBetween("", "c")).ParamName).IsEqualTo("left");
        await Assert.That(Assert.Throws<ArgumentException>(() => new Stringlet("abc").EnumerateBetween("a", "")).ParamName).IsEqualTo("right");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => new Stringlet("abc").EnumerateBetween(default, "c")).ParamName).IsEqualTo("left");
    }

    [Test]
    public async Task NullStateSource()
    {
        await Assert.That(default(Stringlet).Between('(', ')').IsNull).IsTrue();
        await Assert.That(default(Stringlet).Between("(", ")").IsNull).IsTrue();
        await Assert.That(default(Stringlet).TryBetween("", "", out var both)).IsTrue();
        await Assert.That(both.IsNull).IsTrue();
        await Assert.That(All(default(Stringlet).EnumerateBetween('(', ')')).Count).IsEqualTo(0);
    }

    // ---- Property: agreement with IndexOf and Slice ----

    private static readonly Gen<(Slice Slice, string Left, string Right, bool IgnoreCase, bool Ascii)> Inputs_ =
        from ascii in Gen.Bool
        from slice in ascii ? Inputs.AsciiSlice : Inputs.Slice
        from left in ascii ? Inputs.AsciiNeedleFor(slice) : Inputs.NeedleFor(slice)
        from right in ascii ? Inputs.AsciiNeedleFor(slice) : Inputs.NeedleFor(slice)
        from ignoreCase in Gen.Bool
        select (slice, left, right, ignoreCase, ascii);

    /// <summary>The expected match from <paramref name="start"/> by string arithmetic, as (inner start, inner length, next), or null.</summary>
    private static (int Start, int Length, int Next)? Model(string text, int start, string left, string right, StringComparison comparison)
    {
        int l = left.Length == 0 ? start : text.IndexOf(left, start, comparison);
        if (l < 0) return null;
        int from = l + left.Length;
        int r = right.Length == 0 ? from : text.IndexOf(right, from, comparison);
        if (r < 0) return null;
        return (from, r - from, r + right.Length);
    }

    [Test]
    public void BetweenMatchesIndexOf() => Inputs_.Sample(c =>
    {
        StringComparison comparison = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        Stringlet view = c.Slice.View;
        string text = c.Slice.Str;
        string context = $"{c.Slice} left={Slice.Escape(c.Left)} right={Slice.Escape(c.Right)} {comparison}";

        var model = Model(text, 0, c.Left, c.Right, comparison);
        var expected = model is { } m
            ? new Stringlet(c.Slice.Source, c.Slice.Start + m.Start, m.Length)
            : new Stringlet(c.Slice.Source, c.Slice.Start + c.Slice.Length, 0);
        bool found = view.TryBetween(c.Left, c.Right, comparison, out Stringlet tried);
        if (found != model.HasValue || !SameView(tried, expected) || !SameView(view.Between(c.Left, c.Right, comparison), expected))
            throw new InvalidOperationException("Between " + context);
        if (!c.IgnoreCase && SameView(view.Between(c.Left, c.Right), expected) is false)
            throw new InvalidOperationException("Between ordinal overload " + context);

        if (!c.IgnoreCase && c.Left.Length == 1 && c.Right.Length == 1)
        {
            bool charFound = view.TryBetween(c.Left[0], c.Right[0], out Stringlet byChar);
            if (charFound != found || !SameView(byChar, tried)) throw new InvalidOperationException("char overload " + context);
        }

        if (c.Left.Length == 0 || c.Right.Length == 0) return;
        var all = new List<Stringlet>();
        foreach (Stringlet s in view.EnumerateBetween(c.Left, c.Right, comparison)) all.Add(s);
        int position = 0, i = 0;
        while (Model(text, position, c.Left, c.Right, comparison) is { } next)
        {
            if (i >= all.Count || !SameView(all[i], new Stringlet(c.Slice.Source, c.Slice.Start + next.Start, next.Length)))
                throw new InvalidOperationException($"EnumerateBetween element {i} " + context);
            i++;
            position = next.Next;
        }
        if (i != all.Count) throw new InvalidOperationException("EnumerateBetween count " + context);
        if (found != (all.Count > 0) || (found && !SameView(all[0], tried)))
            throw new InvalidOperationException("EnumerateBetween first element " + context);
    }, iter: 5000);

    // --- Keep (spec: delimiter-search, "Keeping delimiters") ---

    [Test]
    public async Task KeepScenarios()
    {
        Stringlet za = "za bz";
        await Assert.That(za.Between("a", "b", Keep.Left).ToString()).IsEqualTo("a ");
        await Assert.That(za.Between("a", "b", Keep.Right).ToString()).IsEqualTo(" b");
        Stringlet call = "f(x)";
        Stringlet both = call.Between('(', ')', Keep.Both);
        await Assert.That(both == "(x)" && both.Start == 1 && ReferenceEquals(both.OriginalString, call.OriginalString)).IsTrue();
        await Assert.That(call.Between('(', ')', Keep.None) == "x" && call.Between('(', ')') == "x").IsTrue();
        await Assert.That(string.Join(",", "{a} {b}".AsStringlet().EnumerateBetween('{', '}', Keep.Both))).IsEqualTo("{a},{b}");
        await Assert.That(string.Join(",", "{a} {b}".AsStringlet().EnumerateBetween("{", "}", Keep.Left))).IsEqualTo("{a,{b");
        Stringlet html = "<B>bold</B>";
        await Assert.That(html.Between("<b>", "</b>", StringComparison.OrdinalIgnoreCase, Keep.Both).ToString()).IsEqualTo("<B>bold</B>");
        Stringlet open = "f(x";
        await Assert.That(open.TryBetween('(', ')', Keep.Both, out Stringlet missing)).IsFalse();
        await Assert.That(missing.Length == 0 && missing.Start == 3 && !missing.IsNull).IsTrue();
        await Assert.That(open.TryBetween("(", ")", Keep.Both, out _)).IsFalse();
    }

    [Test]
    public async Task KeepArgument()
    {
        Stringlet call = "f(x)";
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => call.Between('(', ')', (Keep)4)).ParamName).IsEqualTo("keep");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => call.TryBetween("(", ")", (Keep)255, out _)).ParamName).IsEqualTo("keep");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => call.EnumerateBetween('(', ')', (Keep)8)).ParamName).IsEqualTo("keep");
        // The other arguments are checked first, as in the overloads without Keep.
        await Assert.That(Assert.Throws<ArgumentNullException>(() => call.Between(default, ")", (Keep)4)).ParamName).IsEqualTo("left");
        await Assert.That(Assert.Throws<ArgumentException>(() => call.EnumerateBetween("", ")", Keep.Both)).ParamName).IsEqualTo("left");
    }

    private static readonly Gen<Keep> Keeps = Gen.Int[0, 3].Select(k => (Keep)k);

    [Test]
    public void KeepWidensByTheMatchedDelimiters() => Gen.Select(Inputs_, Keeps).Sample((c, keep) =>
    {
        StringComparison comparison = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        Stringlet view = c.Slice.View;
        string text = c.Slice.Str;
        string context = $"{c.Slice} left={Slice.Escape(c.Left)} right={Slice.Escape(c.Right)} {comparison} {keep}";
        Stringlet Widened((int Start, int Length, int Next) m)
        {
            int first = (keep & Keep.Left) != 0 ? m.Start - c.Left.Length : m.Start;
            int end = (keep & Keep.Right) != 0 ? m.Next : m.Start + m.Length;
            return new Stringlet(c.Slice.Source, c.Slice.Start + first, end - first);
        }

        var model = Model(text, 0, c.Left, c.Right, comparison);
        Stringlet expected = model is { } m ? Widened(m) : new Stringlet(c.Slice.Source, c.Slice.Start + c.Slice.Length, 0);
        bool found = view.TryBetween(c.Left, c.Right, comparison, keep, out Stringlet tried);
        if (found != model.HasValue || !SameView(tried, expected) || !SameView(view.Between(c.Left, c.Right, comparison, keep), expected))
            throw new InvalidOperationException("Between with Keep " + context);
        if (!c.IgnoreCase && !SameView(view.Between(c.Left, c.Right, keep), expected))
            throw new InvalidOperationException("ordinal overload with Keep " + context);
        if (!c.IgnoreCase && c.Left.Length == 1 && c.Right.Length == 1)
        {
            if (view.TryBetween(c.Left[0], c.Right[0], keep, out Stringlet byChar) != found || !SameView(byChar, expected) ||
                !SameView(view.Between(c.Left[0], c.Right[0], keep), expected))
                throw new InvalidOperationException("char overload with Keep " + context);
        }

        if (c.Left.Length == 0 || c.Right.Length == 0) return;
        var all = new List<Stringlet>();
        foreach (Stringlet s in view.EnumerateBetween(c.Left, c.Right, comparison, keep)) all.Add(s);
        int position = 0, i = 0;
        while (Model(text, position, c.Left, c.Right, comparison) is { } next)
        {
            if (i >= all.Count || !SameView(all[i], Widened(next))) throw new InvalidOperationException($"EnumerateBetween element {i} " + context);
            i++;
            position = next.Next;
        }
        if (i != all.Count) throw new InvalidOperationException("EnumerateBetween count " + context);
    }, iter: 5000);

    [Test]
    public async Task ShortAndLongTextFindTheSameDelimiters()
    {
        // Lengths on both sides of the short-text search threshold (12 on .NET 10, 16 on .NET 8), with the delimiters
        // at every position, partly present ("{" without a second "{"), and missing.
        foreach (string left in new[] { "{{", "<b>" })
        {
            string right = left == "{{" ? "}}" : "</b>";
            for (int length = 1; length <= 24; length++)
            {
                for (int at = 0; at < length; at++)
                {
                    char[] chars = new char[length];
                    for (int k = 0; k < length; k++) chars[k] = (char)('a' + k % 3);
                    string body = new(chars);
                    foreach (string text in new[]
                    {
                        body.Insert(at, left), body.Insert(at, left).Insert(Math.Min(length, at + 1) + left.Length, right),
                        body.Insert(at, left.Substring(0, 1)), body.Insert(at, left + right.Substring(0, 1)),
                    })
                    {
                        Stringlet view = new Stringlet("<<" + text + ">>", 2, text.Length);
                        int l = text.IndexOf(left, StringComparison.Ordinal);
                        int r = l < 0 ? -1 : text.IndexOf(right, l + left.Length, StringComparison.Ordinal);
                        string expected = r < 0 ? "" : text.Substring(l + left.Length, r - l - left.Length);
                        await Assert.That(view.Between(left, right).ToString()).IsEqualTo(expected).Because(text);
                        var listed = new List<string>();
                        foreach (Stringlet piece in view.EnumerateBetween(left, right)) listed.Add(piece.ToString());
                        await Assert.That(listed.Count == 0 ? "" : listed[0]).IsEqualTo(expected).Because(text);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Characters and text as delimiters at every distance from 0 to 40, which is on both sides of where .NET Framework goes on with
    /// IndexOf, after pieces that were short or long, and with the last right delimiter just outside the view.
    /// </summary>
    [Test]
    public async Task DelimitersAtEveryDistanceAreAllFound()
    {
        var random = new Random(23);
        for (int gap = 0; gap <= 40; gap++)
        {
            for (int round = 0; round < 6; round++)
            {
                var expected = new List<string>();
                var text = new System.Text.StringBuilder();
                for (int k = 0; k < 6; k++)
                {
                    string piece = new('x', round < 2 ? gap : random.Next(gap + 1));
                    text.Append('y', round % 2 == 0 ? 0 : random.Next(gap + 1)).Append('[').Append(piece).Append(']');
                    expected.Add(piece);
                }
                expected.RemoveAt(5);
                string all = text.ToString();
                var view = new Stringlet("[" + all, 1, all.Length - 1);
                var found = new List<string>();
                foreach (Stringlet piece in view.EnumerateBetween('[', ']')) found.Add(piece.ToString());
                await Assert.That(found.SequenceEqual(expected)).IsTrue().Because(all);
                found.Clear();
                foreach (Stringlet piece in view.EnumerateBetween('[', ']', Keep.Both)) found.Add(piece.Slice(1, piece.Length - 2).ToString());
                await Assert.That(found.SequenceEqual(expected)).IsTrue().Because(all);
                await Assert.That(view.Between('[', ']').ToString()).IsEqualTo(expected[0]).Because(all);
                await Assert.That(view.TryBetween('[', '~', out Stringlet _)).IsFalse();
                foreach (StringComparison comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                {
                    found.Clear();
                    string tags = all.Replace("[", "<b>").Replace("]", "</b>");
                    foreach (Stringlet piece in new Stringlet("<b>" + tags, 3, tags.Length - 1).EnumerateBetween("<b>", "</b>", comparison)) found.Add(piece.ToString());
                    await Assert.That(found.SequenceEqual(expected)).IsTrue().Because(tags);
                }
            }
        }
    }

    [Test]
    public async Task IgnoringCaseNonAsciiTextAroundTheMatchFindsWhatStringFinds()
    {
        // Dotless i and the Kelvin sign fold to ASCII letters on some runtimes. Before the match or with no match they
        // can move it; after the match they can't.
        foreach (string text in new[]
        {
            "<b>x</b> \u0131 \u212A", "\u0131<b>x</b>", "<\u212A>x</b><b>y</b>", "<b>\u0131</B> tail", "no tags \u0131",
            "<B>a</b> <b>b</B> \u212A\u0131", "\u0130<B>i</B>",
        })
        {
            foreach (var (left, right) in new[] { ("<B>", "</B>"), ("<K>", "</K>"), ("<I>", "</I>") })
            {
                var expected = new List<string>();
                for (int at = 0; ;)
                {
                    int l = text.IndexOf(left, at, StringComparison.OrdinalIgnoreCase);
                    if (l < 0) break;
                    int r = text.IndexOf(right, l + left.Length, StringComparison.OrdinalIgnoreCase);
                    if (r < 0) break;
                    expected.Add(text.Substring(l + left.Length, r - l - left.Length));
                    at = r + right.Length;
                }
                var actual = new List<string>();
                foreach (Stringlet piece in new Stringlet("[" + text + "]", 1, text.Length).EnumerateBetween(left, right, StringComparison.OrdinalIgnoreCase))
                    actual.Add(piece.ToString());
                await Assert.That(actual).IsEquivalentTo(expected).Because(text + " " + left);
            }
        }
    }

    /// <summary>
    /// Short text is searched by a loop of its own. The delimiters start with a letter, a character next to the letters or one outside
    /// ASCII, and the text is full of their beginnings, in either case, and of characters that only look like them.
    /// </summary>
    [Test]
    public void DelimitersIgnoringCaseInTextOfEveryLengthMatchString()
    {
        string[] delimiters = { "<B>", "k", "Ks", "[k", "@A", "\u00E9", "k\u00E9", "<\uD801\uDC28", "ss" };
        string[] pieces = { "<b>", "<B", "K", "\u212A", "kS", "k\u017F", "{K", "[K", "`a", "@a", "\u00C9", "K\u00C9", "K\u00E8", "<\uD801\uDC00", "<\uD801\uDC01", "\u00DF", "SS", "x" };
        var random = new Random(11);
        for (int length = 0; length <= 40; length++)
        {
            for (int round = 0; round < 60; round++)
            {
                string text = "";
                while (text.Length < length) text += pieces[random.Next(pieces.Length)];
                foreach (string left in delimiters)
                {
                    string right = delimiters[random.Next(delimiters.Length)];
                    int l = text.IndexOf(left, StringComparison.OrdinalIgnoreCase), from = l + left.Length;
                    int r = l < 0 ? -1 : text.IndexOf(right, from, StringComparison.OrdinalIgnoreCase);
                    string? expected = r < 0 ? null : text.Substring(from, r - from);
                    bool found = new Stringlet("<" + text + ">", 1, text.Length).TryBetween(left, right, StringComparison.OrdinalIgnoreCase, out Stringlet result);
                    if (found != expected is not null || (found && result != expected))
                    {
                        throw new DiffException($"between {Slice.Escape(left)} and {Slice.Escape(right)} in {Slice.Escape(text)}: expected {(expected is null ? "nothing" : Slice.Escape(expected))}");
                    }
                }
            }
        }
    }
}
