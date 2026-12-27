using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.Tests;

public class CoreTests
{
    [Test]
    public async Task ChainedSlicingSharesSource()
    {
        var a = new Stringlet("The Quick Brown");
        Stringlet b = a.Substring(4);
        Stringlet c = b.Substring(1, 6);
        await Assert.That(b.ToString()).IsEqualTo("Quick Brown");
        await Assert.That(c.ToString()).IsEqualTo("uick B");
        await Assert.That(c.Length).IsEqualTo(6);
        await Assert.That(ReferenceEquals(c.OriginalString, a.OriginalString)).IsTrue();
    }

    [Test]
    [Arguments(2, 5)]
    [Arguments(-1, 1)]
    [Arguments(4, 0)]
    [Arguments(0, 4)]
    public async Task OutOfRangeRegionThrows(int start, int length) =>
        await Assert.That(() => new Stringlet("abc", start, length)).Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task ConstructorValidation()
    {
        await Assert.That(() => new Stringlet((string)null!, 0)).Throws<ArgumentNullException>();
        await Assert.That(() => new Stringlet((string)null!, 0, 0)).Throws<ArgumentNullException>();
        await Assert.That(() => new Stringlet("abc", 4)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(new Stringlet("abc", 3).Length).IsEqualTo(0);
        await Assert.That(new Stringlet("abc", 1).ToString()).IsEqualTo("bc");
    }

    [Test]
    public async Task StringStyleConstructors()
    {
        var x = new Stringlet('x', 3);
        await Assert.That(x == "xxx").IsTrue();
        await Assert.That(x.IsWholeString).IsTrue();
        await Assert.That(new Stringlet(new[] { 'a', 'b', 'c' }).ToString()).IsEqualTo("abc");
        await Assert.That(new Stringlet((char[]?)null).ToString()).IsEqualTo("");
        await Assert.That(new Stringlet((char[]?)null).IsNull).IsFalse();
        await Assert.That(new Stringlet(new[] { 'a', 'b', 'c' }, 1, 2).ToString()).IsEqualTo("bc");
        await Assert.That(new Stringlet("hello".AsSpan(1, 3)).ToString()).IsEqualTo("ell");
        await Assert.That(() => new Stringlet('x', -1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Introspection()
    {
        Stringlet s = new Stringlet("hello world").Substring(6);
        await Assert.That(s.Start).IsEqualTo(6);
        await Assert.That(s.Length).IsEqualTo(5);
        await Assert.That(s.OriginalString).IsEqualTo("hello world");
        await Assert.That(s.IsWholeString).IsFalse();
        await Assert.That(new Stringlet("hi").IsWholeString).IsTrue();
        await Assert.That(new Stringlet("hi", 0, 2).IsWholeString).IsTrue();
        await Assert.That(default(Stringlet).IsWholeString).IsFalse();
    }

    [Test]
    public async Task IsEmptyIsTrueWithoutCharacters()
    {
        await Assert.That(new Stringlet("").IsEmpty).IsTrue();
        await Assert.That(new Stringlet("hello", 2, 0).IsEmpty).IsTrue();
        await Assert.That(new Stringlet("hello", 2, 1).IsEmpty).IsFalse();
        await Assert.That(new Stringlet("  ").IsEmpty).IsFalse();
    }

    [Test]
    public async Task IsEmptyIsTrueForTheNullState()
    {
        await Assert.That(default(Stringlet).IsEmpty).IsTrue();
        await Assert.That(new Stringlet((string?)null).IsEmpty).IsTrue();
    }

    [Test]
    public async Task WholeStringToStringIsFree()
    {
        string src = "abc";
        var s = new Stringlet(src);
        await Assert.That(ReferenceEquals(s.ToString(), src)).IsTrue();
        await Assert.That(ReferenceEquals((string?)s, src)).IsTrue();
        await Assert.That(new Stringlet("abcdef", 1, 3).ToString()).IsEqualTo("bcd");
        await Assert.That(new Stringlet("abcdef", 1, 3).ToString(System.Globalization.CultureInfo.InvariantCulture)).IsEqualTo("bcd");
    }

    [Test]
    public async Task Conversions()
    {
        Stringlet s = "abc";
        await Assert.That(s.Length).IsEqualTo(3);
        ReadOnlySpan<char> span = new Stringlet("x123", 1, 3);
        await Assert.That(span.ToString()).IsEqualTo("123");
        await Assert.That((string?)default(Stringlet)).IsNull();
        await Assert.That(new Stringlet("abcd", 1, 2).AsMemory().ToString()).IsEqualTo("bc");
    }

    [Test]
    public async Task NullState()
    {
        Stringlet n = null;
        Stringlet e = "";
        await Assert.That(n.IsNull).IsTrue();
        await Assert.That(n == null).IsTrue();
        await Assert.That(n == e).IsFalse();
        await Assert.That(n.Length).IsEqualTo(0);
        await Assert.That(Stringlet.IsNullOrEmpty(n)).IsTrue();
        await Assert.That(Stringlet.IsNullOrEmpty(e)).IsTrue();
        await Assert.That(Stringlet.IsNullOrWhiteSpace(n)).IsTrue();
        await Assert.That(Stringlet.IsNullOrWhiteSpace(" \t")).IsTrue();
        await Assert.That(Stringlet.IsNullOrWhiteSpace(" x")).IsFalse();
        await Assert.That(n.ToString()).IsEqualTo("");
        await Assert.That((string?)n).IsNull();
        await Assert.That(default(Stringlet).Equals(null)).IsTrue();
        // Instance members behave as on an empty view instead of throwing.
        await Assert.That(n.Trim().Length).IsEqualTo(0);
        await Assert.That(n.IndexOf('a')).IsEqualTo(-1);
        await Assert.That(n.Contains("")).IsTrue();
        await Assert.That(n.ToUpperInvariant().Length).IsEqualTo(0);
        await Assert.That(n.Split(',').Length).IsEqualTo(1);
        await Assert.That(n.AsSpan().Length).IsEqualTo(0);
        await Assert.That(n.GetHashCode()).IsEqualTo(0);
    }

    [Test]
    public async Task Indexer()
    {
        var s = new Stringlet("abcdef", 2, 3);
        await Assert.That(s[0]).IsEqualTo('c');
        await Assert.That(s[2]).IsEqualTo('e');
        await Assert.That(() => s[3]).Throws<IndexOutOfRangeException>();
        await Assert.That(() => s[-1]).Throws<IndexOutOfRangeException>();
        await Assert.That(() => default(Stringlet)[0]).Throws<IndexOutOfRangeException>();
    }

    [Test]
    public async Task RangeSlicing()
    {
        Stringlet s = "The Quick Brown";
        Stringlet r = s[4..^6];
        await Assert.That(r.ToString()).IsEqualTo("Quick");
        await Assert.That(ReferenceEquals(r.OriginalString, s.OriginalString)).IsTrue();
        await Assert.That(s[..3].ToString()).IsEqualTo("The");
        await Assert.That(s[^5..].ToString()).IsEqualTo("Brown");
#if NET6_0_OR_GREATER && !STRINGLET_NETSTANDARD
        await Assert.That(s[^1]).IsEqualTo('n');
        Range range = 1..3;
        await Assert.That(s[range].ToString()).IsEqualTo("he");
#endif
        await Assert.That(() => s.Slice(10, 10)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => s.Slice(16)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task ForeachAndLinq()
    {
        var s = new Stringlet("xa1b22c", 1, 5);
        var chars = new List<char>();
        foreach (char c in s) chars.Add(c);
        await Assert.That(new string(chars.ToArray())).IsEqualTo("a1b22");
        await Assert.That(s.Count(char.IsDigit)).IsEqualTo("a1b22".Count(char.IsDigit));
        await Assert.That(new string(s.Reverse().ToArray())).IsEqualTo("22b1a");
        int n = 0;
        foreach (char _ in default(Stringlet)) n++;
        await Assert.That(n).IsEqualTo(0);
    }

    [Test]
    public async Task DetachSmallSlice()
    {
        string big = new string('x', 100) + "hello" + new string('y', 100);
        Stringlet s = new Stringlet(big).Substring(100, 5).Detach();
        await Assert.That(s.IsWholeString).IsTrue();
        await Assert.That(s.OriginalString!.Length).IsEqualTo(5);
        await Assert.That(s.ToString()).IsEqualTo("hello");
    }

    [Test]
    public async Task DetachThresholds()
    {
        string big = new string('x', 2_000_000);
        Stringlet large = new Stringlet(big, 0, 1_999_000);
        Stringlet kept = large.Detach(1_000_000);
        await Assert.That(ReferenceEquals(kept.OriginalString, big)).IsTrue();
        await Assert.That(kept.Length).IsEqualTo(1_999_000);

        Stringlet small = new Stringlet(big, 5, 10);
        Stringlet detached = small.Detach(1_000_000);
        await Assert.That(detached.Length).IsEqualTo(10);
        await Assert.That(detached.IsWholeString).IsTrue();
        await Assert.That(ReferenceEquals(detached.OriginalString, big)).IsFalse();

        await Assert.That(() => small.Detach(-1)).Throws<ArgumentOutOfRangeException>();
        Stringlet whole = "abc";
        await Assert.That(ReferenceEquals(whole.Detach().OriginalString, whole.OriginalString)).IsTrue();
        await Assert.That(default(Stringlet).Detach().IsNull).IsTrue();
    }

    [Test]
    public async Task DebuggerDisplayShowsRetention()
    {
        Stringlet c = new Stringlet("The Quick Brown").Substring(4).Substring(1, 6);
        await Assert.That(c.DebuggerDisplay).IsEqualTo("\"uick B\" (6 of 15 chars from source)");
        await Assert.That(default(Stringlet).DebuggerDisplay).IsEqualTo("null");
    }

    [Test]
    [Arguments("en-US", "\"needle\" (6 of 1,000,006 chars from source)")]
    [Arguments("de-DE", "\"needle\" (6 of 1.000.006 chars from source)")]
    public async Task DebuggerDisplayUsesCultureThousandsSeparator(string cultureName, string expected)
    {
        if (TestCultures.InvariantMode) expected = expected.Replace("1.000.006", "1,000,006");
        Stringlet needle = new Stringlet(new string('x', 1_000_000) + "needle").Substring(1_000_000);
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        string display;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = TestCultures.New(cultureName);
            display = needle.DebuggerDisplay;
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
        await Assert.That(display).IsEqualTo(expected);
    }

    [Test]
    public async Task SliceProperty()
    {
        CsCheck.Gen.Select(Inputs.Slice, Inputs.Index, Inputs.Index).Sample(t =>
        {
            (Slice s, int a, int b) = t;
            Diff.Same(() => s.Str.AsSpan().Slice(a, b).ToString(), () => s.View.Slice(a, b), () => $"{s}.Slice({a}, {b})");
        }, iter: 2000);
        await Task.CompletedTask;
    }
}

public class ConversionSurfaceTests
{
    [Test]
    public async Task NoImplicitConversionToString()
    {
        var implicitToString = typeof(Stringlet).GetMethods()
            .Where(m => m.Name == "op_Implicit" && m.ReturnType == typeof(string))
            .ToArray();
        var explicitToString = typeof(Stringlet).GetMethods()
            .Where(m => m.Name == "op_Explicit" && m.ReturnType == typeof(string))
            .ToArray();
        await Assert.That(implicitToString.Length).IsEqualTo(0);
        await Assert.That(explicitToString.Length).IsEqualTo(1);
    }
}
