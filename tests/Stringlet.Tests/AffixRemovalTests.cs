namespace Stringlets.Tests;

/// <summary>Removing one prefix or suffix (spec: affix-removal).</summary>
public class AffixRemovalTests
{
    private static bool SameView(Stringlet a, Stringlet b) =>
        ReferenceEquals(a.OriginalString, b.OriginalString) && a.Start == b.Start && a.Length == b.Length;

    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task PrefixPresent()
    {
        string source = "/api/orders";
        Stringlet rest = new Stringlet(source).RemovePrefix("/api");
        await Assert.That(rest == "/orders").IsTrue();
        await Assert.That(ReferenceEquals(rest.OriginalString, source)).IsTrue();
    }

    [Test]
    public async Task PrefixAbsent()
    {
        var input = new Stringlet("x/web/home", 1, 9);
        await Assert.That(SameView(input.RemovePrefix("/api"), input)).IsTrue();
        await Assert.That(SameView(input.RemoveSuffix("/api"), input)).IsTrue();
        await Assert.That(SameView(input.RemovePrefix('?'), input)).IsTrue();
        await Assert.That(SameView(input.RemoveSuffix('?'), input)).IsTrue();
    }

    [Test]
    public async Task OnlyOneOccurrence()
    {
        await Assert.That(((Stringlet)"--verbose").RemovePrefix('-') == "-verbose").IsTrue();
        await Assert.That(((Stringlet)"file.txt.txt").RemoveSuffix(".txt") == "file.txt").IsTrue();
        await Assert.That(((Stringlet)"a;;").RemoveSuffix(';') == "a;").IsTrue();
    }

    [Test]
    public async Task CommandDispatch()
    {
        Stringlet s = "GET /index";
        await Assert.That(s.TryRemovePrefix("GET ", out var path)).IsTrue();
        await Assert.That(path == "/index").IsTrue();
        await Assert.That(((Stringlet)"name;").TryRemoveSuffix(';', out var name)).IsTrue();
        await Assert.That(name == "name").IsTrue();
    }

    [Test]
    public async Task Absent()
    {
        Stringlet s = "POST /x";
        await Assert.That(s.TryRemovePrefix("GET ", out var path)).IsFalse();
        await Assert.That(SameView(path, s)).IsTrue();
        await Assert.That(s.TryRemoveSuffix('?', out var rest)).IsFalse();
        await Assert.That(SameView(rest, s)).IsTrue();
    }

    [Test]
    public async Task OrdinalByDefault() =>
        await Assert.That(((Stringlet)"Content-Type").RemovePrefix("content-") == "Content-Type").IsTrue();

    [Test]
    public async Task IgnoreCase()
    {
        Stringlet s = "Content-Type";
        await Assert.That(s.RemovePrefix("content-", StringComparison.OrdinalIgnoreCase) == "Type").IsTrue();
        await Assert.That(s.RemoveSuffix("-TYPE", StringComparison.OrdinalIgnoreCase) == "Content").IsTrue();
    }

    [Test]
    public async Task CultureComparisonRejected()
    {
        Stringlet s = "ax";
        foreach (StringComparison c in new[] { StringComparison.CurrentCulture, StringComparison.InvariantCulture, StringComparison.InvariantCultureIgnoreCase, (StringComparison)(-1) })
        {
            await Assert.That(Assert.Throws<ArgumentException>(() => s.RemoveSuffix("x", c)).ParamName).IsEqualTo("comparisonType");
            await Assert.That(Assert.Throws<ArgumentException>(() => s.RemovePrefix("x", c)).ParamName).IsEqualTo("comparisonType");
            await Assert.That(Assert.Throws<ArgumentException>(() => s.TryRemovePrefix("x", c, out _)).ParamName).IsEqualTo("comparisonType");
            await Assert.That(Assert.Throws<ArgumentException>(() => s.TryRemoveSuffix("x", c, out _)).ParamName).IsEqualTo("comparisonType");
        }
    }

    [Test]
    public async Task EmptyAffix()
    {
        Stringlet s = "abc";
        await Assert.That(s.TryRemoveSuffix("", out var rest)).IsTrue();
        await Assert.That(SameView(rest, s)).IsTrue();
        await Assert.That(s.TryRemovePrefix("", out var rest2)).IsTrue();
        await Assert.That(SameView(rest2, s)).IsTrue();
        await Assert.That(SameView(s.RemovePrefix(""), s)).IsTrue();
    }

    [Test]
    public async Task NullStateSource()
    {
        Stringlet none = default;
        await Assert.That(none.RemovePrefix("a").IsNull).IsTrue();
        await Assert.That(none.TryRemovePrefix("a", out var rest)).IsFalse();
        await Assert.That(none.TryRemovePrefix("", out var rest2)).IsTrue();
        await Assert.That(rest.IsNull && rest2.IsNull).IsTrue();
        await Assert.That(none.RemoveSuffix('a').IsNull && none.RemovePrefix('a').IsNull).IsTrue();
    }

    [Test]
    public async Task NullStateAffix()
    {
        Stringlet s = "abc";
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.RemovePrefix(default(Stringlet))).ParamName).IsEqualTo("prefix");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.RemoveSuffix(default(Stringlet))).ParamName).IsEqualTo("suffix");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.TryRemovePrefix(default(Stringlet), StringComparison.Ordinal, out _)).ParamName).IsEqualTo("prefix");
    }

    // ---- Properties ----

    private const string Alphabet = "aAbBéÉßİi\ud801\udc28\ud801\udc00";

    private static readonly Gen<(string Text, int Start, int Length, string Affix, bool IgnoreCase)> Inputs =
        from text in Gen.String[Gen.Char[Alphabet], 0, 8]
        from start in Gen.Int[0, text.Length]
        from length in Gen.Int[0, text.Length - start]
        from affix in Gen.String[Gen.Char[Alphabet], 0, 3]
        from ignoreCase in Gen.Bool
        select (text, start, length, affix, ignoreCase);

    private static void Expect(bool expectedPresent, Stringlet expectedRest, bool present, Stringlet rest, string context)
    {
        if (present != expectedPresent || !SameView(rest, expectedRest))
            throw new InvalidOperationException($"{context}: present {present}, rest {Slice.Escape(rest.ToString())}");
    }

    [Test]
    public void MatchesStartsWithAndEndsWith() => Inputs.Sample(c =>
    {
        var view = new Stringlet(c.Text, c.Start, c.Length);
        StringComparison comparison = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        Stringlet affix = c.Affix;
        string context = $"{Slice.Escape(view.ToString())} / {Slice.Escape(c.Affix)} / {comparison}";

        bool starts = view.StartsWith(affix, comparison);
        Stringlet withoutPrefix = starts ? view.Slice(affix.Length) : view;
        Expect(starts, withoutPrefix, view.TryRemovePrefix(affix, comparison, out var rest), rest, "TryRemovePrefix " + context);
        Expect(starts, withoutPrefix, starts, view.RemovePrefix(affix, comparison), "RemovePrefix " + context);

        bool ends = view.EndsWith(affix, comparison);
        Stringlet withoutSuffix = ends ? view.Slice(0, view.Length - affix.Length) : view;
        Expect(ends, withoutSuffix, view.TryRemoveSuffix(affix, comparison, out rest), rest, "TryRemoveSuffix " + context);
        Expect(ends, withoutSuffix, ends, view.RemoveSuffix(affix, comparison), "RemoveSuffix " + context);

        if (!c.IgnoreCase)
        {
            Expect(starts, withoutPrefix, view.TryRemovePrefix(affix, out rest), rest, "TryRemovePrefix default " + context);
            Expect(ends, withoutSuffix, view.TryRemoveSuffix(affix, out rest), rest, "TryRemoveSuffix default " + context);
            if (c.Affix.Length == 1)
            {
                Expect(starts, withoutPrefix, view.TryRemovePrefix(c.Affix[0], out rest), rest, "TryRemovePrefix char " + context);
                Expect(ends, withoutSuffix, view.TryRemoveSuffix(c.Affix[0], out rest), rest, "TryRemoveSuffix char " + context);
            }
        }
    });
}
