namespace Stringlets.Tests;

/// <summary>Splitting once at the first or last separator (spec: split-once).</summary>
public class SplitOnceTests
{
    private static bool SameView(Stringlet a, Stringlet b) =>
        ReferenceEquals(a.OriginalString, b.OriginalString) && a.Start == b.Start && a.Length == b.Length;

    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task KeyAndValue()
    {
        Stringlet s = "name=Ishmael=sailor";
        await Assert.That(s.TrySplitFirst('=', out var key, out var value)).IsTrue();
        await Assert.That(key == "name").IsTrue();
        await Assert.That(value == "Ishmael=sailor").IsTrue();
    }

    [Test]
    public async Task MultiCharacterSeparator()
    {
        Stringlet s = "a::b::c";
        await Assert.That(s.TrySplitFirst("::", out var before, out var after)).IsTrue();
        await Assert.That(before == "a").IsTrue();
        await Assert.That(after == "b::c").IsTrue();
    }

    [Test]
    public async Task ViewsOverTheSource()
    {
        string source = "[[key=value]]";
        var slice = new Stringlet(source, 2, 9);
        await Assert.That(slice.TrySplitFirst('=', out var before, out var after)).IsTrue();
        await Assert.That(ReferenceEquals(before.OriginalString, source) && ReferenceEquals(after.OriginalString, source)).IsTrue();
        await Assert.That(before.Start).IsEqualTo(2);
        await Assert.That(after.Start).IsEqualTo(6);
        await Assert.That(after == "value").IsTrue();
    }

    [Test]
    public async Task SeparatorAtTheEdges()
    {
        await Assert.That(((Stringlet)"=x").TrySplitFirst('=', out var b1, out var a1)).IsTrue();
        await Assert.That(b1 == "" && a1 == "x").IsTrue();
        await Assert.That(((Stringlet)"x=").TrySplitFirst('=', out var b2, out var a2)).IsTrue();
        await Assert.That(b2 == "x" && a2 == "").IsTrue();
    }

    [Test]
    public async Task FileExtension()
    {
        await Assert.That(((Stringlet)"archive.tar.gz").TrySplitLast('.', out var name, out var extension)).IsTrue();
        await Assert.That(name == "archive.tar").IsTrue();
        await Assert.That(extension == "gz").IsTrue();
    }

    [Test]
    public async Task OverlappingSeparator()
    {
        await Assert.That(((Stringlet)"aaa").TrySplitLast("aa", out var before, out var after)).IsTrue();
        await Assert.That(before == "a").IsTrue();
        await Assert.That(after == "").IsTrue();
    }

    [Test]
    public async Task NoSeparator()
    {
        var input = new Stringlet("[localhost]", 1, 9);
        await Assert.That(input.TrySplitFirst(':', out var host, out var port)).IsFalse();
        await Assert.That(SameView(host, input)).IsTrue();
        await Assert.That(port.Length).IsEqualTo(0);
        await Assert.That(port.IsNull).IsFalse();
        await Assert.That(input.TrySplitLast("::", out var host2, out var port2)).IsFalse();
        await Assert.That(SameView(host2, input) && port2.Length == 0 && !port2.IsNull).IsTrue();
    }

    [Test]
    public async Task EmptySeparator()
    {
        Stringlet s = "abc";
        await Assert.That(s.TrySplitFirst("", out var b1, out var a1)).IsTrue();
        await Assert.That(b1 == "" && a1 == "abc").IsTrue();
        await Assert.That(s.TrySplitLast("", out var b2, out var a2)).IsTrue();
        await Assert.That(b2 == "abc" && a2 == "").IsTrue();
        await Assert.That(s.TrySplitLast("", StringComparison.OrdinalIgnoreCase, out var b3, out var a3)).IsTrue();
        await Assert.That(b3 == "abc" && a3 == "").IsTrue();
    }

    [Test]
    public async Task NullStateSource()
    {
        Stringlet none = default;
        await Assert.That(none.TrySplitFirst('=', out var a, out var b)).IsFalse();
        await Assert.That(none.TrySplitFirst("", out var c, out var d)).IsTrue();
        await Assert.That(a.IsNull && b.IsNull && c.IsNull && d.IsNull).IsTrue();
        await Assert.That(none.TrySplitLast("x", out var e, out var f)).IsFalse();
        await Assert.That(e.IsNull && f.IsNull).IsTrue();
    }

    [Test]
    public async Task NullStateSeparator()
    {
        Stringlet s = "a=b";
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.TrySplitFirst(default(Stringlet), out _, out _)).ParamName).IsEqualTo("separator");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.TrySplitLast(default(Stringlet), StringComparison.Ordinal, out _, out _)).ParamName).IsEqualTo("separator");
    }

    [Test]
    public async Task CultureComparisonRejected()
    {
        Stringlet s = "axb";
        foreach (StringComparison c in new[] { StringComparison.CurrentCulture, StringComparison.CurrentCultureIgnoreCase, StringComparison.InvariantCulture, StringComparison.InvariantCultureIgnoreCase, (StringComparison)99 })
        {
            await Assert.That(Assert.Throws<ArgumentException>(() => s.TrySplitFirst("x", c, out _, out _)).ParamName).IsEqualTo("comparisonType");
            await Assert.That(Assert.Throws<ArgumentException>(() => s.TrySplitLast("x", c, out _, out _)).ParamName).IsEqualTo("comparisonType");
        }
    }

    [Test]
    public async Task CaseInsensitiveSeparator()
    {
        Stringlet s = "SELECT a FROM t";
        await Assert.That(s.TrySplitFirst(" from ", StringComparison.OrdinalIgnoreCase, out var cols, out var table)).IsTrue();
        await Assert.That(cols == "SELECT a").IsTrue();
        await Assert.That(table == "t").IsTrue();
        await Assert.That(s.TrySplitFirst(" from ", out _, out _)).IsFalse();
    }

    // ---- Properties ----

    private const string Alphabet = "aAbB=éÉßİi\ud801\udc28\ud801\udc00";

    private static readonly Gen<(string Text, int Start, int Length, string Separator, bool IgnoreCase)> Inputs =
        from text in Gen.String[Gen.Char[Alphabet], 0, 16]
        from start in Gen.Int[0, text.Length]
        from length in Gen.Int[0, text.Length - start]
        from separator in Gen.String[Gen.Char[Alphabet], 1, 3]
        from ignoreCase in Gen.Bool
        select (text, start, length, separator, ignoreCase);

    private static void Expect(Stringlet view, int index, int separatorLength, bool found, Stringlet before, Stringlet after, string context)
    {
        bool expectedFound = index >= 0;
        Stringlet expectedBefore = expectedFound ? view.Slice(0, index) : view;
        Stringlet expectedAfter = expectedFound ? view.Slice(index + separatorLength) : view.Slice(view.Length);
        if (found != expectedFound || !SameView(before, expectedBefore) || !SameView(after, expectedAfter))
            throw new InvalidOperationException($"{context}: found {found}, before {Slice.Escape(before.ToString())}, after {Slice.Escape(after.ToString())}; expected index {index}");
    }

    [Test]
    public void MatchesIndexOfAndLastIndexOf() => Inputs.Sample(c =>
    {
        var view = new Stringlet(c.Text, c.Start, c.Length);
        StringComparison comparison = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string context = $"{Slice.Escape(view.ToString())} / {Slice.Escape(c.Separator)} / {comparison}";
        Stringlet separator = c.Separator;

        bool found = view.TrySplitFirst(separator, comparison, out var before, out var after);
        Expect(view, view.IndexOf(separator, comparison), separator.Length, found, before, after, "First " + context);
        found = view.TrySplitLast(separator, comparison, out before, out after);
        Expect(view, view.LastIndexOf(separator, comparison), separator.Length, found, before, after, "Last " + context);

        if (!c.IgnoreCase)
        {
            found = view.TrySplitFirst(separator, out before, out after);
            Expect(view, view.IndexOf(separator, StringComparison.Ordinal), separator.Length, found, before, after, "First default " + context);
            found = view.TrySplitLast(separator, out before, out after);
            Expect(view, view.LastIndexOf(separator, StringComparison.Ordinal), separator.Length, found, before, after, "Last default " + context);

            char ch = c.Separator[0];
            found = view.TrySplitFirst(ch, out before, out after);
            Expect(view, view.IndexOf(ch), 1, found, before, after, "First char " + context);
            found = view.TrySplitLast(ch, out before, out after);
            Expect(view, view.LastIndexOf(ch), 1, found, before, after, "Last char " + context);
        }
    });
}
