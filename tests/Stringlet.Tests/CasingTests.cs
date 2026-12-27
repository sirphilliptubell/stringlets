using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Stringlets.Tests;

/// <summary>The BCL result each <see cref="Casing"/> value must match (spec: casing-conversion, "Casing semantics").</summary>
internal static class CasingOracle
{
    public static readonly Casing[] All = (Casing[])Enum.GetValues(typeof(Casing));

    public static readonly Gen<Casing> Values = Gen.Int[0, All.Length - 1].Select(i => All[i]);

    /// <summary>Casing-sensitive text: the shared alphabet plus Deseret letters (supplementary-plane case pairs) and Greek.</summary>
    public static readonly Gen<char> Char = Gen.OneOf(Inputs.Char, Gen.Char["\uD801\uDC00\uDC28ΣσςǅＡａ"]);

    public static readonly Gen<Slice> Slice =
        Gen.Select(Gen.String[Char, 0, 20], Gen.String[Char, 0, 60], Gen.String[Char, 0, 20])
            .Select((pre, mid, post) => new Slice(pre + mid + post, pre.Length, mid.Length));

    public static string Apply(string s, Casing casing) => casing switch
    {
        Casing.Unchanged => s,
        Casing.Upper => s.ToUpper(CultureInfo.CurrentCulture),
        Casing.Lower => s.ToLower(CultureInfo.CurrentCulture),
        Casing.UpperInvariant => s.ToUpperInvariant(),
        Casing.LowerInvariant => s.ToLowerInvariant(),
        Casing.UpperAscii => new string(s.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 32) : c).ToArray()),
        Casing.LowerAscii => new string(s.Select(c => c is >= 'A' and <= 'Z' ? (char)(c + 32) : c).ToArray()),
        _ => throw new ArgumentOutOfRangeException(nameof(casing)),
    };
}

public class CasingTests
{
    [Test]
    public async Task EnumShape()
    {
        Type type = typeof(Casing);
        await Assert.That(Enum.GetUnderlyingType(type)).IsEqualTo(typeof(byte));
        await Assert.That(type.GetCustomAttribute<FlagsAttribute>()).IsNull();
        await Assert.That(string.Join(",", Enum.GetNames(type))).IsEqualTo("Unchanged,Upper,Lower,UpperInvariant,LowerInvariant,UpperAscii,LowerAscii");
        await Assert.That(Convert.ToInt32(Enum.Parse(type, "Unchanged"))).IsEqualTo(0);
        await Assert.That(Activator.CreateInstance(type)).IsEqualTo((object)Casing.Unchanged);
    }

    [Test]
    public async Task EveryBmpCharMatchesTheBcl()
    {
        // Each char alone, and after an ASCII prefix so the scan's ASCII fast path hands over mid-string.
        var failures = new List<string>();
        Diff.InCultures(() =>
        {
            for (int c = 0; c <= char.MaxValue; c++)
            {
                if (char.IsSurrogate((char)c)) continue;
                string single = ((char)c).ToString();
                string padded = "ab" + single;
                foreach (Casing casing in CasingOracle.All)
                {
                    Check(single, new Stringlet(single), casing, failures);
                    Check(padded, new Stringlet("x" + padded + "y", 1, 3), casing, failures);
                }
            }
        });
        await Assert.That(failures.Take(10)).IsEmpty();
    }

    private static void Check(string text, Stringlet view, Casing casing, List<string> failures)
    {
        string expected = CasingOracle.Apply(text, casing);
        string actual = view.ToString(casing);
        if (actual != expected) failures.Add($"{CultureInfo.CurrentCulture.Name} {casing} {Slice.Escape(text)}: {Slice.Escape(expected)} vs {Slice.Escape(actual)}");
        var copy = new char[text.Length];
        view.CopyTo(copy, casing);
        if (new string(copy) != expected) failures.Add($"CopyTo {CultureInfo.CurrentCulture.Name} {casing} {Slice.Escape(text)}");
    }

    [Test]
    public async Task RandomViewsMatchTheBcl()
    {
        Diff.InCultures(() => Gen.Select(CasingOracle.Slice, CasingOracle.Values).Sample((s, casing) =>
        {
            string expected = CasingOracle.Apply(s.Str, casing);
            string actual = s.View.ToString(casing);
            if (actual != expected) throw new Exception($"{casing} {s}: expected {Slice.Escape(expected)}, got {Slice.Escape(actual)}");
            var buffer = new char[s.Length + 2];
            buffer[s.Length] = '#';
            if (!s.View.TryCopyTo(buffer, casing) || new string(buffer, 0, s.Length) != expected || buffer[s.Length] != '#')
                throw new Exception($"TryCopyTo {casing} {s}");
        }, iter: 2000));
        await Task.CompletedTask;
    }

    [Test]
    public async Task SupplementaryLettersConvertAsPairs()
    {
        const string deseret = "\uD801\uDC28\uD801\uDC29x"; // 𐐨𐐩x
        await Assert.That(new Stringlet(deseret).ToString(Casing.UpperInvariant)).IsEqualTo(deseret.ToUpperInvariant());
        await Assert.That(new Stringlet("ab" + deseret, 2, 5).ToString(Casing.UpperInvariant)).IsEqualTo(deseret.ToUpperInvariant());
    }

    [Test]
    public async Task CurrentCultureIsReadAtTheCall()
    {
        CultureInfo old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = TestCultures.Get("tr-TR");
            await Assert.That(new Stringlet("i").ToString(Casing.Upper)).IsEqualTo(TestCultures.InvariantMode ? "I" : "\u0130");
            await Assert.That(new Stringlet("i").ToString(Casing.UpperInvariant)).IsEqualTo("I");
            await Assert.That(new Stringlet("I").ToString(Casing.Lower)).IsEqualTo(TestCultures.InvariantMode ? "i" : "\u0131");
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    [Test]
    public async Task AsciiCasingLeavesOtherCharactersAlone()
    {
        await Assert.That(new Stringlet("straße é").ToString(Casing.UpperAscii)).IsEqualTo("STRAßE é");
        await Assert.That(new Stringlet("ÀBC İ").ToString(Casing.LowerAscii)).IsEqualTo("Àbc İ");
    }

    [Test]
    public async Task UnchangedWholeStringIsReturnedAsIs()
    {
        string source = "abc";
        await Assert.That(ReferenceEquals(new Stringlet(source).ToString(Casing.LowerInvariant), source)).IsTrue();
        await Assert.That(ReferenceEquals(new Stringlet(source).ToString(Casing.LowerAscii), source)).IsTrue();
        await Assert.That(ReferenceEquals(new Stringlet(source).ToString(Casing.Unchanged), source)).IsTrue();
        await Assert.That(ReferenceEquals(new Stringlet("ABC").ToString(Casing.UpperInvariant), "ABC")).IsTrue();
    }

    [Test]
    public async Task SlicesAndNullState()
    {
        var view = new Stringlet("xxHello Worldxx", 2, 11);
        await Assert.That(view.ToString(Casing.UpperInvariant)).IsEqualTo("HELLO WORLD");
        await Assert.That(view.ToString(Casing.Unchanged)).IsEqualTo(view.ToString());
        await Assert.That(new Stringlet("xxhixx", 2, 2).ToString(Casing.LowerInvariant)).IsEqualTo("hi");
        await Assert.That(default(Stringlet).ToString(Casing.UpperInvariant)).IsEqualTo(string.Empty);
        await Assert.That(new Stringlet((string?)null).ToString(Casing.Lower)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task CopyToWritesOnlyTheView()
    {
        var buffer = new char[10];
        buffer.AsSpan().Fill('#');
        new Stringlet("HeLLo").CopyTo(buffer, Casing.LowerInvariant);
        await Assert.That(new string(buffer)).IsEqualTo("hello#####");

        Assert.Throws<ArgumentException>(() => new Stringlet("HeLLo").CopyTo(new char[4], Casing.LowerInvariant));
        await Assert.That(Assert.Throws<ArgumentException>(() => new Stringlet("HeLLo").CopyTo(new char[4], Casing.Upper)).ParamName).IsEqualTo("destination");

        var shortBuffer = new char[] { '1', '2' };
        await Assert.That(new Stringlet("abc").TryCopyTo(shortBuffer, Casing.UpperInvariant)).IsFalse();
        await Assert.That(new string(shortBuffer)).IsEqualTo("12");
        await Assert.That(default(Stringlet).TryCopyTo(Span<char>.Empty, Casing.UpperInvariant)).IsTrue();
    }

    [Test]
    public async Task UndefinedCasingIsRejected()
    {
        const Casing bad = (Casing)200;
        var view = new Stringlet("abc");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => view.ToString(bad)).ParamName).IsEqualTo("casing");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => view.CopyTo(new char[3], bad)).ParamName).IsEqualTo("casing");
        var buffer = new char[] { 'x', 'y', 'z' };
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => view.TryCopyTo(buffer, bad)).ParamName).IsEqualTo("casing");
        await Assert.That(new string(buffer)).IsEqualTo("xyz");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => default(Stringlet).ToString(bad)).ParamName).IsEqualTo("casing");
    }

#if NET8_0_OR_GREATER
    [Test]
    public async Task StringletStaysSixteenBytes()
    {
        if (IntPtr.Size != 8) return;
        await Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Stringlet>()).IsEqualTo(16);
    }
#endif
}

public class BuilderCasingTests
{
    private static readonly string Long = "The Quick Brown Fox Jumps Over The Lazy Dog, \uD801\uDC28 again and again";

    [Test]
    public async Task AppendAndInsertConvert()
    {
        using var b = new StringletBuilder();
        b.Append((Stringlet)"Hello", Casing.UpperInvariant);
        await Assert.That(b.ToString()).IsEqualTo("HELLO");

        using var c = new StringletBuilder("ad");
        await Assert.That(ReferenceEquals(c.Insert(1, "BC", Casing.LowerInvariant), c)).IsTrue();
        await Assert.That(c.ToString()).IsEqualTo("abcd");
        c.Insert(4, new Stringlet("xxEFxx", 2, 2), Casing.LowerAscii).Append("!", Casing.Upper);
        await Assert.That(c.ToString()).IsEqualTo("abcdef!");

        await Assert.That(BuildWithValueBuilder()).IsEqualTo(">> abHELLO" + Long.ToUpperInvariant());
    }

    private static string BuildWithValueBuilder()
    {
        var v = new ValueStringletBuilder(stackalloc char[4]);
        v.Append((Stringlet)"Hello", Casing.UpperInvariant);
        v.Insert(0, ">> ", Casing.Unchanged);
        v.Insert(3, new Stringlet("xABx", 1, 2), Casing.LowerInvariant);
        v.Append(Long, Casing.UpperInvariant);
        string text = v.ToString();
        v.Dispose();
        return text;
    }

    [Test]
    public async Task NullAndEmptyValuesAppendNothing()
    {
        using var b = new StringletBuilder("x");
        b.Append((string?)null, Casing.Upper).Append(default(Stringlet), Casing.Upper).Insert(0, (string?)null, Casing.Lower).Insert(1, Stringlet.Empty, Casing.Lower);
        await Assert.That(b.ToString()).IsEqualTo("x");

        await Assert.That(ValueBuilderLengthAfterEmptyAppends()).IsEqualTo(0);
    }

    private static int ValueBuilderLengthAfterEmptyAppends()
    {
        var v = new ValueStringletBuilder(stackalloc char[4]);
        v.Append((string?)null, Casing.Upper);
        v.Insert(0, default(Stringlet), Casing.Upper);
        int length = v.Length;
        v.Dispose();
        return length;
    }

    [Test]
    public async Task UndefinedCasingIsRejected()
    {
        const Casing bad = (Casing)7;
        using var b = new StringletBuilder("abc");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => b.Append("x", bad)).ParamName).IsEqualTo("casing");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => b.Append((Stringlet)"x", bad)).ParamName).IsEqualTo("casing");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => b.Insert(0, "x", bad)).ParamName).IsEqualTo("casing");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => b.Insert(0, (Stringlet)"x", bad)).ParamName).IsEqualTo("casing");
        await Assert.That(b.ToString()).IsEqualTo("abc");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            var v = new ValueStringletBuilder(stackalloc char[4]);
            try { v.Append("x", bad); }
            finally { v.Dispose(); }
        }).ParamName).IsEqualTo("casing");
    }

    [Test]
    public async Task CultureIsReadAtTheCall()
    {
        CultureInfo old = CultureInfo.CurrentCulture;
        using var b = new StringletBuilder();
        try
        {
            CultureInfo.CurrentCulture = TestCultures.Get("tr-TR");
            b.Append("i", Casing.Upper);
            CultureInfo.CurrentCulture = TestCultures.Get("en-US");
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
        await Assert.That(b.ToString()).IsEqualTo(TestCultures.InvariantMode ? "I" : "\u0130");
    }

    [Test]
    public async Task EveryReaderSeesConvertedText()
    {
        using var b = new StringletBuilder();
        string expected = "";
        for (int i = 0; i < 300; i++)
        {
            // Long pieces at varying offsets force chunk boundaries, including inside the surrogate pair.
            b.Append(new Stringlet(Long, i % 7, Long.Length - i % 7), Casing.UpperInvariant);
            b.Append("é", Casing.Upper);
            expected += Long.Substring(i % 7).ToUpperInvariant() + "é".ToUpper(CultureInfo.CurrentCulture);
        }
        await Assert.That(b.ToString()).IsEqualTo(expected);
        var chunks = new StringBuilder();
        foreach (ReadOnlyMemory<char> chunk in b.GetChunks()) chunks.Append(chunk.ToArray());
        await Assert.That(chunks.ToString()).IsEqualTo(expected);
        await Assert.That(b[5]).IsEqualTo(expected[5]);
        await Assert.That(b.Equals(expected.AsSpan())).IsTrue();
        await Assert.That(b.ToStringlet(10, 40).ToString()).IsEqualTo(expected.Substring(10, 40));
    }

    [Test]
    public async Task UnchangedKeepsZeroCopy()
    {
        using var b = new StringletBuilder();
        b.Append(Long, Casing.Unchanged);
        await Assert.That(ReferenceEquals(b.ToString(), Long)).IsTrue();
        using var c = new StringletBuilder();
        c.Append(Long, Casing.UpperInvariant);
        await Assert.That(ReferenceEquals(c.ToStringlet().OriginalString, Long)).IsFalse();
    }
}
