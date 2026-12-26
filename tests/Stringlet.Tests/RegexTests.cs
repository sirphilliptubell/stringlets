using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stringlets.Tests;

/// <summary>Regex matching and splitting (spec: regex-matching). Results must equal the runtime's on <c>s.ToString()</c>.</summary>
public class RegexTests
{
    private static string[] Texts(IEnumerable<Stringlet> pieces) => pieces.Select(p => p.ToString()).ToArray();

    private static Regex R(string pattern, RegexOptions options = RegexOptions.None) => new(pattern, options);

    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task WordsInASlice()
    {
        Stringlet s = new("the cat sat on", 4, 7);
        List<Stringlet> matches = s.EnumerateMatches(R(@"\w+")).ToList();
        await Assert.That(Texts(matches)).IsEquivalentTo(new[] { "cat", "sat" });
        await Assert.That(matches.All(m => ReferenceEquals(m.OriginalString, s.OriginalString))).IsTrue();
        await Assert.That(matches[1].Start).IsEqualTo(8);
    }

    [Test]
    public async Task EmptyMatchesMatchTheRuntime()
    {
        Stringlet s = "ab";
        await Assert.That(s.EnumerateMatches(R("x*")).Select(m => m.Start).ToArray()).IsEquivalentTo(new[] { 0, 1, 2 });
        await Assert.That(s.EnumerateMatches(R("x*")).All(m => m.Length == 0)).IsTrue();
    }

    [Test]
    public async Task RightToLeftComesLastFirst()
    {
        Stringlet s = new("-a1b22c333-", 1, 9);
        await Assert.That(Texts(s.EnumerateMatches(R(@"\d+", RegexOptions.RightToLeft)))).IsEquivalentTo(new[] { "333", "22", "1" });
    }

    [Test]
    public async Task ViewIsTheWholeInput()
    {
        Stringlet bc = new("abc", 1, 2);
        await Assert.That(Texts(bc.EnumerateMatches(R("^b")))).IsEquivalentTo(new[] { "b" });
        await Assert.That(bc.EnumerateMatches(R("(?<=a)b")).Any()).IsFalse();
        await Assert.That(Texts(bc.EnumerateMatches(R(@"\bb")))).IsEquivalentTo(new[] { "b" });
    }

    [Test]
    public async Task EnumerableWorksWithLinqAndTwice()
    {
        RegexMatchEnumerable matches = ((Stringlet)"one two three").EnumerateMatches(R(@"\w+"));
        await Assert.That(matches.Select(m => m.ToString()).ToList()).IsEquivalentTo(new List<string> { "one", "two", "three" });
        await Assert.That(Texts(matches)).IsEquivalentTo(Texts(matches));
        await Assert.That(matches.Count()).IsEqualTo(3);
    }

    [Test]
    public async Task SplitExamples()
    {
        await Assert.That(Texts(((Stringlet)"a , b,c").Split(R(@"\s*,\s*")))).IsEquivalentTo(new[] { "a", "b", "c" });
        await Assert.That(Texts(((Stringlet)"a,b,c").Split(R(","), 2))).IsEquivalentTo(new[] { "a", "b,c" });
        await Assert.That(Texts(((Stringlet)"a,b").Split(R("(,)")))).IsEquivalentTo(new[] { "a", "b" });
        await Assert.That(Texts(new Stringlet("[x;y]", 1, 3).EnumerateSplit(R(";")))).IsEquivalentTo(new[] { "x", "y" });
        await Assert.That(() => ((Stringlet)"a").Split(R(","), -1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task IsMatchAndCountOnSlices()
    {
        Stringlet cat = new("the cat sat", 4, 3);
        await Assert.That(R("^cat$").IsMatch(cat)).IsTrue();
        await Assert.That(StringletRegexExtensions.IsMatch(R("^cat$"), cat)).IsTrue();
        await Assert.That(R("a").Count((Stringlet)"banana")).IsEqualTo(3);
        await Assert.That(StringletRegexExtensions.Count(R("a"), new Stringlet("banana", 1, 3))).IsEqualTo(2);
    }

    [Test]
    public async Task NullArgumentsAndNullState()
    {
        Stringlet s = "abc";
        await Assert.That(() => s.EnumerateMatches(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => s.EnumerateSplit((Regex)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => s.Split((Regex)null!)).Throws<ArgumentNullException>();
        await Assert.That(() => StringletRegexExtensions.IsMatch(null!, s)).Throws<ArgumentNullException>();
        await Assert.That(() => StringletRegexExtensions.Count(null!, s)).Throws<ArgumentNullException>();

        Stringlet none = default;
        List<Stringlet> matches = none.EnumerateMatches(R("x*")).ToList();
        await Assert.That(matches.Count).IsEqualTo(1);
        await Assert.That(matches[0].Length).IsEqualTo(0);
        await Assert.That(Texts(none.Split(R(",")))).IsEquivalentTo(new[] { "" });
        await Assert.That(StringletRegexExtensions.IsMatch(R("^$"), none)).IsTrue();
        await Assert.That(StringletRegexExtensions.Count(R("a"), none)).IsEqualTo(0);
    }

    // ---- Properties against the runtime on ToString() ----

    private static readonly string[] Patterns =
    {
        @"\w+", "x*", "", @"\b", "(?<=a)b", "(?=b)", "^", "$", "^a", "a$", @"\Ga", "a|ab", "[ab]*?", "(a)|b", @"\s+", "b+?",
        @"(?<!b)a", "a(?!b)", ".", @"\W*",
    };

    private static readonly RegexOptions[] Options =
    {
        RegexOptions.None, RegexOptions.RightToLeft, RegexOptions.IgnoreCase, RegexOptions.ExplicitCapture,
        RegexOptions.Multiline, RegexOptions.RightToLeft | RegexOptions.Multiline, RegexOptions.Singleline,
    };

    private static readonly Gen<string> Text = Gen.String[Gen.Char["ab A_\n"], 0, 16];

    private static readonly Gen<Slice> Slices =
        Gen.Select(Text, Text, Text).Select((pre, mid, post) => new Slice(pre + mid + post, pre.Length, mid.Length));

    private static readonly Gen<(Slice Slice, Regex Regex)> Cases =
        Gen.Select(Slices, Gen.Int[0, Patterns.Length - 1], Gen.Int[0, Options.Length - 1])
            .Select((s, p, o) => (s, R(Patterns[p], Options[o])));

    [Test]
    public void MatchesEqualTheRuntime() => Cases.Sample(c =>
    {
        (Slice slice, Regex regex) = c;
        string where = $"{slice}, /{regex}/ {regex.Options}";
        var expected = regex.Matches(slice.Str).Cast<Match>().Select(m => (m.Index, m.Length)).ToList();
        var actual = slice.View.EnumerateMatches(regex).Select(m =>
        {
            if (!ReferenceEquals(m.OriginalString, slice.Source)) throw new InvalidOperationException($"{where}: source");
            return (m.Start - slice.Start, m.Length);
        }).ToList();
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"{where}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
        }
        if (StringletRegexExtensions.IsMatch(regex, slice.View) != regex.IsMatch(slice.Str)) throw new InvalidOperationException($"{where}: IsMatch");
        if (StringletRegexExtensions.Count(regex, slice.View) != expected.Count) throw new InvalidOperationException($"{where}: Count");
    });

    private static readonly Gen<int> SplitCount = Gen.Int[0, 4];

    /// <summary>Against <c>Regex.Split</c>, whose results match <c>EnumerateSplits</c> for capture-free left-to-right patterns.</summary>
    [Test]
    public void SplitEqualsRegexSplit() => Gen.Select(Cases, SplitCount).Sample((c, count) =>
    {
        (Slice slice, Regex regex) = c;
        if (regex.RightToLeft) return;
        var plain = new Regex(regex.ToString(), regex.Options | RegexOptions.ExplicitCapture);
        string[] expected = plain.Split(slice.Str, count);
        string[] actual = Texts(slice.View.Split(plain, count));
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"{slice}, /{plain}/ {plain.Options}, count {count}: expected [{string.Join("|", expected.Select(Slice.Escape))}], got [{string.Join("|", actual.Select(Slice.Escape))}]");
        }
    });

    /// <summary>The array and the enumerator find the pieces separately; right to left too.</summary>
    [Test]
    public void SplitEqualsEnumerateSplit() => Gen.Select(Cases, SplitCount).Sample((c, count) =>
    {
        (Slice slice, Regex regex) = c;
        Stringlet[] array = slice.View.Split(regex, count);
        var pieces = new List<Stringlet>();
        foreach (Stringlet piece in slice.View.EnumerateSplit(regex, count)) pieces.Add(piece);
        if (!array.Select(p => (p.Start, p.ToString())).SequenceEqual(pieces.Select(p => (p.Start, p.ToString()))))
        {
            throw new InvalidOperationException($"{slice}, /{regex}/ {regex.Options}, count {count}: [{string.Join("|", Texts(array).Select(Slice.Escape))}], enumerated [{string.Join("|", Texts(pieces).Select(Slice.Escape))}]");
        }
    });

#if NET9_0_OR_GREATER
    [Test]
    public void SplitEqualsEnumerateSplits() => Gen.Select(Cases, SplitCount).Sample((c, count) =>
    {
        (Slice slice, Regex regex) = c;
        var expected = new List<string>();
        try
        {
            foreach (Range r in regex.EnumerateSplits(slice.Str.AsSpan(), count)) expected.Add(slice.Str[r]);
        }
        catch (ArgumentOutOfRangeException) when (count == 1 && !regex.RightToLeft)
        {
            // The runtime throws here (a negative Index, seen on .NET 10 and 11). Regex.Split and the right-to-left case
            // both give the whole input for count 1, which is what EnumerateSplit returns.
            expected = new List<string> { slice.Str };
        }
        string[] actual = Texts(slice.View.EnumerateSplit(regex, count));
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"{slice}, /{regex}/ {regex.Options}, count {count}: expected [{string.Join("|", expected.Select(Slice.Escape))}], got [{string.Join("|", actual.Select(Slice.Escape))}]");
        }
    });
#endif

#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
    // ---- Allocations ----

    private static readonly Regex Word = new(@"\w+");
    private static readonly Regex Comma = new(",");
    private static readonly string Source = "prefix: alpha, beta, gamma, delta, epsilon :suffix";
    private static int s_sink;

    [Test]
    public async Task MatchLoopDoesNotAllocate()
    {
        Stringlet s = new(Source, 8, Source.Length - 16);
        await Assert.That(Allocations.Measure(() =>
        {
            int n = 0;
            foreach (Stringlet m in s.EnumerateMatches(Word)) n += m.Length;
            s_sink = n;
        })).IsEqualTo(0);
    }

    [Test]
    public async Task SplitLoopDoesNotAllocate()
    {
        Stringlet s = new(Source, 8, Source.Length - 16);
        await Assert.That(Allocations.Measure(() =>
        {
            int n = 0;
            foreach (Stringlet piece in s.EnumerateSplit(Comma)) n += piece.Length;
            s_sink = n;
        })).IsEqualTo(0);
    }
#endif
}
