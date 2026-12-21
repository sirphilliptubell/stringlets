using CsCheck;

namespace Stringlets.Tests;

/// <summary>
/// Before/After/BeforeLast/AfterLast (spec: split-once) and views relative to the source string: Preceding, Following,
/// Through, Until, GapTo, their Try forms and SharesSourceWith (spec: source-navigation).
/// </summary>
public class RelativeSliceTests
{
    private static bool SameView(Stringlet a, Stringlet b) =>
        ReferenceEquals(a.OriginalString, b.OriginalString) && a.Start == b.Start && a.Length == b.Length;

    private const string Sentence = "The quick brown fox jumps";

    private static Stringlet Word(string source, string word) => new(source, source.IndexOf(word, StringComparison.Ordinal), word.Length);

    // ---- split-once: Before / After ----

    [Test]
    public async Task ChainedSearch()
    {
        Stringlet s = "quick brown fox";
        await Assert.That(s.Before("brown").Trim() == "quick").IsTrue();
        await Assert.That(s.After("brown").Trim() == "fox").IsTrue();
    }

    [Test]
    public async Task LastOccurrence()
    {
        Stringlet s = "archive.tar.gz";
        await Assert.That(s.BeforeLast('.') == "archive.tar").IsTrue();
        await Assert.That(s.AfterLast('.') == "gz").IsTrue();
        await Assert.That(s.Before('.') == "archive").IsTrue();
        await Assert.That(s.After('.') == "tar.gz").IsTrue();
    }

    [Test]
    public async Task SeparatorNotFound()
    {
        string source = "[localhost]";
        var s = new Stringlet(source, 1, 9);
        await Assert.That(SameView(s.Before(':'), s)).IsTrue();
        Stringlet after = s.After(':');
        await Assert.That(after.IsNull).IsFalse();
        await Assert.That(after.Length).IsEqualTo(0);
        await Assert.That(ReferenceEquals(after.OriginalString, source) && after.Start == 10).IsTrue();
    }

    [Test]
    public async Task IgnoringCase()
    {
        Stringlet s = "quick Brown";
        await Assert.That(SameView(s.Before("brown"), s)).IsTrue();
        await Assert.That(s.Before("brown", StringComparison.OrdinalIgnoreCase) == "quick ").IsTrue();
        await Assert.That(s.After("BROWN", StringComparison.OrdinalIgnoreCase) == "").IsTrue();
    }

    [Test]
    public async Task SearchArgumentErrors()
    {
        Stringlet s = "a=b";
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.After(default(Stringlet))).ParamName).IsEqualTo("separator");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => s.BeforeLast(default(Stringlet), StringComparison.Ordinal)).ParamName).IsEqualTo("separator");
        foreach (var c in new[] { StringComparison.InvariantCulture, StringComparison.CurrentCultureIgnoreCase, (StringComparison)42 })
        {
            await Assert.That(Assert.Throws<ArgumentException>(() => s.Before("=", c)).ParamName).IsEqualTo("comparisonType");
            await Assert.That(Assert.Throws<ArgumentException>(() => s.AfterLast("=", c)).ParamName).IsEqualTo("comparisonType");
        }
    }

    private const string Alphabet = "aAbB=éÉßİi\ud801\udc28\ud801\udc00";

    private static readonly Gen<(string Text, int Start, int Length, string Separator, bool IgnoreCase, bool Null)> SearchInputs =
        from text in Gen.String[Gen.Char[Alphabet], 0, 16]
        from start in Gen.Int[0, text.Length]
        from length in Gen.Int[0, text.Length - start]
        from separator in Gen.String[Gen.Char[Alphabet], 0, 3]
        from ignoreCase in Gen.Bool
        from isNull in Gen.Int[0, 15].Select(i => i == 0)
        select (text, start, length, separator, ignoreCase, isNull);

    private static void Same(Stringlet actual, Stringlet expected, string what)
    {
        if (!SameView(actual, expected))
            throw new InvalidOperationException($"{what}: got {Slice.Escape(actual.OriginalString)}@{actual.Start}+{actual.Length}, expected @{expected.Start}+{expected.Length}");
    }

    [Test]
    public void SearchMatchesTheSplitMethods() => SearchInputs.Sample(c =>
    {
        Stringlet view = c.Null ? default : new Stringlet(c.Text, c.Start, c.Length);
        StringComparison comparison = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string context = $"{Slice.Escape(view.ToString())} / {Slice.Escape(c.Separator)} / {comparison}";
        Stringlet separator = c.Separator;

        view.TrySplitFirst(separator, comparison, out var before, out var after);
        Same(view.Before(separator, comparison), before, "Before " + context);
        Same(view.After(separator, comparison), after, "After " + context);
        view.TrySplitLast(separator, comparison, out before, out after);
        Same(view.BeforeLast(separator, comparison), before, "BeforeLast " + context);
        Same(view.AfterLast(separator, comparison), after, "AfterLast " + context);

        view.TrySplitFirst(separator, out before, out after);
        Same(view.Before(separator), before, "Before default " + context);
        Same(view.After(separator), after, "After default " + context);
        view.TrySplitLast(separator, out before, out after);
        Same(view.BeforeLast(separator), before, "BeforeLast default " + context);
        Same(view.AfterLast(separator), after, "AfterLast default " + context);

        if (c.Separator.Length > 0)
        {
            char ch = c.Separator[0];
            view.TrySplitFirst(ch, out before, out after);
            Same(view.Before(ch), before, "Before char " + context);
            Same(view.After(ch), after, "After char " + context);
            view.TrySplitLast(ch, out before, out after);
            Same(view.BeforeLast(ch), before, "BeforeLast char " + context);
            Same(view.AfterLast(ch), after, "AfterLast char " + context);
        }
    }, iter: 5000);

    // ---- split-once: TryBefore / TryAfter / TryBeforeLast / TryAfterLast ----

    [Test]
    public async Task TrySearchScenarios()
    {
        await Assert.That("key=value".AsStringlet().TryAfter('=', out Stringlet value) && value == "value").IsTrue();
        Stringlet host = "localhost";
        await Assert.That(host.TryBefore(':', out Stringlet before)).IsFalse();
        await Assert.That(SameView(before, host)).IsTrue();
        await Assert.That(host.TryAfter(':', out Stringlet after)).IsFalse();
        await Assert.That(after.Length == 0 && after.Start == host.Length && !after.IsNull).IsTrue();
        Stringlet file = "archive.tar.gz";
        await Assert.That(file.TryBeforeLast('.', out Stringlet name) && name == "archive.tar").IsTrue();
        await Assert.That(file.TryAfterLast('.', out Stringlet extension) && extension == "gz").IsTrue();
        Stringlet header = "Content-Type: text";
        await Assert.That(header.TryAfter("content-type: ", StringComparison.OrdinalIgnoreCase, out Stringlet type) && type == "text").IsTrue();
        await Assert.That(header.TryAfter("content-type: ", out _)).IsFalse();
    }

    [Test]
    public async Task TrySearchArguments()
    {
        Stringlet pair = "a=b";
        await Assert.That(Assert.Throws<ArgumentNullException>(() => pair.TryAfter(default(Stringlet), out _)).ParamName).IsEqualTo("separator");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => pair.TryBeforeLast(default(Stringlet), out _)).ParamName).IsEqualTo("separator");
        await Assert.That(Assert.Throws<ArgumentException>(() => pair.TryBefore("=", StringComparison.InvariantCulture, out _)).ParamName).IsEqualTo("comparisonType");
        await Assert.That(Assert.Throws<ArgumentException>(() => pair.TryAfterLast("=", (StringComparison)99, out _)).ParamName).IsEqualTo("comparisonType");
    }

    [Test]
    public void TrySearchMatchesTheSplitMethods() => SearchInputs.Sample(c =>
    {
        Stringlet view = c.Null ? default : new Stringlet(c.Text, c.Start, c.Length);
        StringComparison comparison = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string context = $"{Slice.Escape(view.ToString())} / {Slice.Escape(c.Separator)} / {comparison}";
        Stringlet separator = c.Separator;

        void Check(string what, bool expectedFound, bool found, Stringlet result, Stringlet expected)
        {
            if (found != expectedFound) throw new InvalidOperationException($"{what} returned {found} {context}");
            Same(result, expected, what + " " + context);
        }

        bool first = view.TrySplitFirst(separator, comparison, out _, out _);
        bool last = view.TrySplitLast(separator, comparison, out _, out _);
        Check("TryBefore", first, view.TryBefore(separator, comparison, out Stringlet r), r, view.Before(separator, comparison));
        Check("TryAfter", first, view.TryAfter(separator, comparison, out r), r, view.After(separator, comparison));
        Check("TryBeforeLast", last, view.TryBeforeLast(separator, comparison, out r), r, view.BeforeLast(separator, comparison));
        Check("TryAfterLast", last, view.TryAfterLast(separator, comparison, out r), r, view.AfterLast(separator, comparison));
        if (!c.IgnoreCase)
        {
            Check("TryBefore default", first, view.TryBefore(separator, out r), r, view.Before(separator));
            Check("TryAfterLast default", last, view.TryAfterLast(separator, out r), r, view.AfterLast(separator));
        }
        if (c.Separator.Length > 0)
        {
            char ch = c.Separator[0];
            bool firstChar = view.TrySplitFirst(ch, out _, out _), lastChar = view.TrySplitLast(ch, out _, out _);
            Check("TryBefore char", firstChar, view.TryBefore(ch, out r), r, view.Before(ch));
            Check("TryAfter char", firstChar, view.TryAfter(ch, out r), r, view.After(ch));
            Check("TryBeforeLast char", lastChar, view.TryBeforeLast(ch, out r), r, view.BeforeLast(ch));
            Check("TryAfterLast char", lastChar, view.TryAfterLast(ch, out r), r, view.AfterLast(ch));
        }
    }, iter: 5000);

    // ---- source-navigation: Preceding / Following ----

    [Test]
    public async Task AroundAWord()
    {
        string source = "The quick brown";
        Stringlet quick = Word(source, "quick");
        await Assert.That(quick.Preceding == "The ").IsTrue();
        await Assert.That(quick.Following == " brown").IsTrue();
        await Assert.That(ReferenceEquals(quick.Preceding.OriginalString, source)).IsTrue();
        await Assert.That(ReferenceEquals(quick.Following.OriginalString, source)).IsTrue();
    }

    [Test]
    public async Task AtTheEdges()
    {
        string source = "The quick brown";
        Stringlet the = Word(source, "The");
        Stringlet brown = Word(source, "brown");
        await Assert.That(SameView(the.Preceding, new Stringlet(source, 0, 0))).IsTrue();
        await Assert.That(SameView(brown.Following, new Stringlet(source, source.Length, 0))).IsTrue();
        await Assert.That(the.Preceding.IsNull || brown.Following.IsNull).IsFalse();
    }

    [Test]
    public async Task WholeStringAndNullState()
    {
        string source = "whole";
        Stringlet whole = source;
        await Assert.That(SameView(whole.Preceding, new Stringlet(source, 0, 0))).IsTrue();
        await Assert.That(SameView(whole.Following, new Stringlet(source, 5, 0))).IsTrue();
        await Assert.That(default(Stringlet).Preceding.IsNull).IsTrue();
        await Assert.That(default(Stringlet).Following.IsNull).IsTrue();
    }

    [Test]
    public async Task CopiesLoseTheSurroundingText()
    {
        Stringlet copy = Word("The quick brown", "quick").Detach();
        await Assert.That(copy == "quick").IsTrue();
        await Assert.That(copy.Preceding.Length + copy.Following.Length).IsEqualTo(0);
    }

    // ---- Through / Until / GapTo ----

    [Test]
    public async Task Ranges()
    {
        Stringlet quick = Word(Sentence, "quick"), fox = Word(Sentence, "fox");
        await Assert.That(quick.Through(fox) == "quick brown fox").IsTrue();
        await Assert.That(quick.Until(fox) == "quick brown ").IsTrue();
        await Assert.That(quick.GapTo(fox) == " brown ").IsTrue();
        await Assert.That(quick.Following.Through(fox) == " brown fox").IsTrue();
        await Assert.That(ReferenceEquals(quick.Through(fox).OriginalString, Sentence)).IsTrue();
    }

    [Test]
    public async Task RangeEdgeCases()
    {
        Stringlet quick = Word(Sentence, "quick");
        await Assert.That(SameView(quick.Through(quick), quick)).IsTrue();
        Stringlet until = quick.Until(quick);
        await Assert.That(until.Length == 0 && until.Start == quick.Start && !until.IsNull).IsTrue();
        Stringlet adjacent = new(Sentence, quick.Start + quick.Length, 1);
        Stringlet between = quick.GapTo(adjacent);
        await Assert.That(between.Length == 0 && between.Start == adjacent.Start && !between.IsNull).IsTrue();
    }

    [Test]
    public async Task RangeArgumentErrors()
    {
        Stringlet quick = Word(Sentence, "quick"), fox = Word(Sentence, "fox");
        Stringlet otherFox = Word(new string(Sentence.ToCharArray()), "fox");
        Stringlet inside = new(Sentence, quick.Start + 2, 5);

        var different = Assert.Throws<ArgumentException>(() => quick.Through(otherFox));
        await Assert.That(different.GetType()).IsEqualTo(typeof(ArgumentException));
        await Assert.That(different.ParamName).IsEqualTo("other");
        await Assert.That(different.Message).Contains("TryThrough");
        await Assert.That(Assert.Throws<ArgumentException>(() => default(Stringlet).Until(fox)).GetType()).IsEqualTo(typeof(ArgumentException));

        var order = Assert.Throws<ArgumentOutOfRangeException>(() => fox.Until(quick));
        await Assert.That(order.ParamName).IsEqualTo("other");
        await Assert.That(order.Message).Contains("TryUntil");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => quick.GapTo(inside)).ParamName).IsEqualTo("other");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => fox.Through(quick)).ParamName).IsEqualTo("other");

        await Assert.That(Assert.Throws<ArgumentNullException>(() => quick.Through(default)).ParamName).IsEqualTo("other");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => quick.Until(default)).ParamName).IsEqualTo("other");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => default(Stringlet).GapTo(default)).ParamName).IsEqualTo("other");
    }

    [Test]
    public async Task TryForms()
    {
        Stringlet quick = Word(Sentence, "quick"), fox = Word(Sentence, "fox");
        Stringlet otherFox = Word(new string(Sentence.ToCharArray()), "fox");

        await Assert.That(quick.TryGapTo(fox, out var middle)).IsTrue();
        await Assert.That(middle == " brown ").IsTrue();
        await Assert.That(quick.TryThrough(otherFox, out var none)).IsFalse();
        await Assert.That(none.IsNull).IsTrue();
        await Assert.That(fox.TryUntil(quick, out none)).IsFalse();
        await Assert.That(none.IsNull).IsTrue();
        await Assert.That(default(Stringlet).TryThrough(fox, out _) || quick.TryThrough(default, out _)).IsFalse();
        await Assert.That(default(Stringlet).TryGapTo(default, out _) || default(Stringlet).TryUntil(default, out _)).IsFalse();
    }

    [Test]
    public async Task SameSourceCheck()
    {
        Stringlet quick = Word(Sentence, "quick"), fox = Word(Sentence, "fox");
        Stringlet otherQuick = Word(new string(Sentence.ToCharArray()), "quick");
        await Assert.That(quick.SharesSourceWith(fox)).IsTrue();
        await Assert.That(quick.SharesSourceWith(otherQuick)).IsFalse();
        await Assert.That(quick == otherQuick).IsTrue();
        await Assert.That(default(Stringlet).SharesSourceWith(default)).IsFalse();
        await Assert.That(quick.SharesSourceWith(default) || default(Stringlet).SharesSourceWith(quick)).IsFalse();
    }

    // ---- Property: the range methods agree with position arithmetic, and the Try forms with the throwing forms ----

    private enum Other { Same, Copy, Null }

    private static readonly Gen<(string Text, int AStart, int ALength, int BStart, int BLength, Other Other, bool NullThis)> RangeInputs =
        from text in Gen.String[Gen.Char['a', 'e'], 0, 12]
        from aStart in Gen.Int[0, text.Length]
        from aLength in Gen.Int[0, text.Length - aStart]
        from bStart in Gen.Int[0, text.Length]
        from bLength in Gen.Int[0, text.Length - bStart]
        from other in Gen.Int[0, 9].Select(i => i == 0 ? Other.Copy : i == 1 ? Other.Null : Other.Same)
        from nullThis in Gen.Int[0, 19].Select(i => i == 0)
        select (text, aStart, aLength, bStart, bLength, other, nullThis);

    [Test]
    public void RangesMatchPositionArithmetic() => RangeInputs.Sample(c =>
    {
        string source = c.Text;
        Stringlet a = c.NullThis ? default : new Stringlet(source, c.AStart, c.ALength);
        // A copy of "" is string.Empty itself, so it still shares the source.
        string copy = new string(source.ToCharArray());
        Stringlet b = c.Other switch
        {
            Other.Null => default,
            Other.Copy => new Stringlet(copy, c.BStart, c.BLength),
            _ => new Stringlet(source, c.BStart, c.BLength),
        };
        int aEnd = c.AStart + c.ALength, bEnd = c.BStart + c.BLength;
        string context = $"{Slice.Escape(source)} a@{c.AStart}+{c.ALength} b@{c.BStart}+{c.BLength} {c.Other} nullThis={c.NullThis}";

        bool shared = !c.NullThis && (c.Other == Other.Same || (c.Other == Other.Copy && ReferenceEquals(copy, source)));
        if (a.SharesSourceWith(b) != shared) throw new InvalidOperationException("SharesSourceWith " + context);
        Type? sourceError = c.Other == Other.Null ? typeof(ArgumentNullException) : shared ? null : typeof(ArgumentException);

        Check("Through", bEnd >= c.AStart, c.AStart, bEnd, a.Through, (Stringlet o, out Stringlet r) => a.TryThrough(o, out r));
        Check("Until", c.BStart >= c.AStart, c.AStart, c.BStart, a.Until, (Stringlet o, out Stringlet r) => a.TryUntil(o, out r));
        Check("GapTo", c.BStart >= aEnd, aEnd, c.BStart, a.GapTo, (Stringlet o, out Stringlet r) => a.TryGapTo(o, out r));

        void Check(string name, bool inOrder, int start, int end, Func<Stringlet, Stringlet> throwing, TryRange tryForm)
        {
            Type? expectedError = sourceError ?? (inOrder ? null : typeof(ArgumentOutOfRangeException));
            bool ok = tryForm(b, out Stringlet tried);
            if (ok != (expectedError is null)) throw new InvalidOperationException($"Try{name} returned {ok}: {context}");
            if (!ok && !tried.IsNull) throw new InvalidOperationException($"Try{name} result not null: {context}");

            Stringlet thrown = default;
            Type? actualError = null;
            try { thrown = throwing(b); }
            catch (Exception e) { actualError = e.GetType(); }
            if (actualError != expectedError) throw new InvalidOperationException($"{name} threw {actualError?.Name ?? "nothing"}, expected {expectedError?.Name ?? "nothing"}: {context}");
            if (expectedError is not null) return;

            var expected = new Stringlet(source, start, end - start);
            if (!SameView(tried, expected) || !SameView(thrown, expected) || thrown.ToString() != source.Substring(start, end - start))
                throw new InvalidOperationException($"{name} gave {Slice.Escape(thrown.ToString())}: {context}");
        }
    }, iter: 5000);

    private delegate bool TryRange(Stringlet other, out Stringlet result);
}
