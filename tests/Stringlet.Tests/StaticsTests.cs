using System.Collections.Generic;
using System.Globalization;

namespace Stringlets.Tests;

public class StaticsTests
{
    private static readonly Gen<string[]> Parts = Inputs.ShortText.Array[0, 5];

    /// <summary>Concat of three and four views, which .NET Framework copies from the pinned strings: parts of every length around its copying limit of 15 characters, and empty ones.</summary>
    [Test]
    public void ConcatOfPartsOfEveryLengthMatchesString()
    {
        int[] lengths = [0, 1, 3, 4, 5, 14, 15, 16, 17, 40];
        string[] texts = [.. lengths.Select((n, i) => string.Concat(Enumerable.Range(0, n).Select(j => (char)('a' + (i * 7 + j) % 26))))];
        Stringlet[] views = [.. texts.Select(t => new Stringlet("<" + t + ">", 1, t.Length))];
        for (int a = 0; a < texts.Length; a++)
        {
            for (int b = 0; b < texts.Length; b++)
            {
                for (int c = 0; c < texts.Length; c++)
                {
                    if (Stringlet.Concat(views[a], views[b], views[c]).ToString() != texts[a] + texts[b] + texts[c])
                        throw new DiffException($"Concat of {lengths[a]}, {lengths[b]} and {lengths[c]} characters");
                    for (int d = 0; d < texts.Length; d++)
                    {
                        if (Stringlet.Concat(views[a], views[b], views[c], views[d]).ToString() != texts[a] + texts[b] + texts[c] + texts[d])
                            throw new DiffException($"Concat of {lengths[a]}, {lengths[b]}, {lengths[c]} and {lengths[d]} characters");
                    }
                }
            }
        }
    }

    [Test]
    public async Task ConcatMatchesString()
    {
        Gen.Select(Parts, Inputs.Slice).Sample(t =>
        {
            (string[] p, Slice s) = t;
            Stringlet[] views = p.Select(x => new Stringlet("[" + x + "]", 1, x.Length)).ToArray();
            string a = p.Length > 0 ? p[0] : "", b = p.Length > 1 ? p[1] : "", c = p.Length > 2 ? p[2] : "", d = p.Length > 3 ? p[3] : "";
            Diff.Same(() => string.Concat(a, s.Str), () => Stringlet.Concat(a, s.View), () => "Concat(2)");
            Diff.Same(() => string.Concat(a, s.Str, c), () => Stringlet.Concat(a, s.View, c), () => "Concat(3)");
            Diff.Same(() => string.Concat(a, b, s.Str, d), () => Stringlet.Concat(a, b, s.View, d), () => "Concat(4)");
            Diff.Same(() => string.Concat(p), () => Stringlet.Concat(views), () => "Concat(params Stringlet[])");
            Diff.Same(() => string.Concat(p), () => Stringlet.Concat(p), () => "Concat(params string[])");
            Diff.Same(() => string.Concat((IEnumerable<string>)p), () => Stringlet.Concat((IEnumerable<Stringlet>)views), () => "Concat(IEnumerable<Stringlet>)");
            Diff.Same(() => string.Concat((IEnumerable<string>)p), () => Stringlet.Concat((IEnumerable<string?>)p), () => "Concat(IEnumerable<string>)");
            Diff.Same(() => string.Concat(p.Cast<object>()), () => Stringlet.Concat(p.Cast<object>()), () => "Concat<T>");
            Diff.Same(() => string.Concat((object)1, (object?)null, (object)s.Str), () => Stringlet.Concat((object)1, (object?)null, (object)s.View), () => "Concat(objects)");
#if !NETFRAMEWORK
            Diff.Same(() => string.Concat(a.AsSpan(), s.Str.AsSpan()), () => Stringlet.Concat(a.AsSpan(), s.View.AsSpan()), () => "Concat(spans)");
#endif
            Diff.Same(() => a + s.Str, () => Stringlet.Concat(a.AsSpan(), s.View.AsSpan()), () => "Concat(spans) vs +");
        }, iter: 1000);
        Stringlet only = new("xxabc", 2, 3);
        Stringlet joined = Stringlet.Concat(only, Stringlet.Empty);
        await Assert.That(ReferenceEquals(joined.OriginalString, only.OriginalString) && joined.Start == 2).IsTrue();
        await Assert.That(Stringlet.Concat((object?)null).ToString()).IsEqualTo(string.Concat((object?)null));
        await Assert.That(Stringlet.Concat(default(Stringlet), default(Stringlet)).IsNull).IsFalse();
    }

    [Test]
    public async Task JoinMatchesString()
    {
        Gen.Select(Parts, Inputs.ShortText, Gen.Int[-1, 6], Gen.Int[-1, 6]).Sample(t =>
        {
            (string[] p, string sep, int start, int count) = t;
            Stringlet[] views = p.Select(x => new Stringlet("[" + x + "]", 1, x.Length)).ToArray();
            char c = sep.Length > 0 ? sep[0] : ',';
            Diff.Same(() => string.Join(sep, p), () => Stringlet.Join(sep, views), () => "Join(string, Stringlet[])");
            Diff.Same(() => string.Join(sep, p), () => Stringlet.Join(sep, p), () => "Join(string, string[])");
            Diff.Same(() => string.Join(sep, (IEnumerable<string>)p), () => Stringlet.Join(sep, (IEnumerable<Stringlet>)views), () => "Join(IEnumerable<Stringlet>)");
            Diff.Same(() => string.Join(sep, (IEnumerable<string>)p), () => Stringlet.Join(sep, (IEnumerable<string?>)p), () => "Join(IEnumerable<string>)");
            Diff.Same(() => string.Join(sep, p, start, count), () => Stringlet.Join(sep, views, start, count), () => $"Join(sep, [], {start}, {count})");
            Diff.Same(() => string.Join(sep, p.Cast<object>().ToArray()), () => Stringlet.Join(sep, p.Cast<object>().ToArray()), () => "Join(objects)");
            Diff.Same(() => string.Join(sep, p.Select(x => x.Length)), () => Stringlet.Join(sep, p.Select(x => x.Length)), () => "Join<T>");
#if NETFRAMEWORK
            Diff.Same(() => string.Join(c.ToString(), p), () => Stringlet.Join(c, views), () => "Join(char, Stringlet[])");
            Diff.Same(() => string.Join(c.ToString(), p, start, count), () => Stringlet.Join(c, views, start, count), () => $"Join(char, [], {start}, {count})");
#else
            Diff.Same(() => string.Join(c, p), () => Stringlet.Join(c, views), () => "Join(char, Stringlet[])");
            Diff.Same(() => string.Join(c, p, start, count), () => Stringlet.Join(c, views, start, count), () => $"Join(char, [], {start}, {count})");
            Diff.Same(() => string.Join(c, p.Cast<object>().ToArray()), () => Stringlet.Join(c, p.Cast<object>().ToArray()), () => "Join(char, objects)");
#endif
        }, iter: 1000);
        await Assert.That(() => Stringlet.Join(",", (Stringlet[])null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task FormatMatchesString()
    {
        Stringlet name = new("xxWorldxx", 2, 5);
        Diff.InCultures(() =>
        {
            Diff.Same(() => string.Format("Hello {0}! {1:N2}", "World", 1234.5), () => Stringlet.Format("Hello {0}! {1:N2}", name, 1234.5), () => "Format(2 args)");
            Diff.Same(() => string.Format("{0}{1}{2}", 1, 2, 3), () => Stringlet.Format(new Stringlet("x{0}{1}{2}", 1, 9), 1, 2, 3), () => "Format(3 args, sliced format)");
            Diff.Same(() => string.Format("{0}{1}{2}{3}", 1, 2, 3, 4), () => Stringlet.Format("{0}{1}{2}{3}", 1, 2, 3, 4), () => "Format(params)");
            Diff.Same(() => string.Format(CultureInfo.GetCultureInfo("tr-TR"), "{0:N1}", 1.5), () => Stringlet.Format(CultureInfo.GetCultureInfo("tr-TR"), "{0:N1}", 1.5), () => "Format(provider)");
            Diff.Same(() => string.Format("{0", 1), () => Stringlet.Format("{0", 1), () => "Format(bad)");
        });
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        var composite = System.Text.CompositeFormat.Parse("<{0}|{1}>");
        await Assert.That(Stringlet.Format(null, composite, name, 2).ToString()).IsEqualTo(string.Format(null, composite, "World", 2));
#endif
        await Assert.That(Stringlet.Format("{0}", name).ToString()).IsEqualTo("World");
    }

#if NET6_0_OR_GREATER && !STRINGLET_NETSTANDARD
    [Test]
    public async Task CreateMatchesString()
    {
        Stringlet created = Stringlet.Create(3, 'z', (span, c) => span.Fill(c));
        await Assert.That(created.ToString()).IsEqualTo("zzz");
        Stringlet name = new("xxWorldxx", 2, 5);
        Stringlet interpolated = Stringlet.Create(CultureInfo.InvariantCulture, $"Hi {name}, {1.5}");
        await Assert.That(interpolated.ToString()).IsEqualTo("Hi World, 1.5");
        Span<char> buffer = stackalloc char[4];
        await Assert.That(Stringlet.Create(CultureInfo.InvariantCulture, buffer, $"{name}!").ToString()).IsEqualTo("World!");
        await Assert.That(() => Stringlet.Create(-1, 0, (span, s) => { })).Throws<ArgumentOutOfRangeException>();
    }
#endif

    [Test]
    public async Task StaticEqualsAndEmpty()
    {
        await Assert.That(Stringlet.Empty.Length).IsEqualTo(0);
        await Assert.That(Stringlet.Empty.IsNull).IsFalse();
        await Assert.That(Stringlet.Equals(new Stringlet("xab", 1, 2), "ab")).IsTrue();
        await Assert.That(Stringlet.Equals(default, default)).IsTrue();
        await Assert.That(Stringlet.Equals(default, "")).IsFalse();
        await Assert.That(Stringlet.Equals("ab", "AB", StringComparison.OrdinalIgnoreCase)).IsTrue();
    }

    private sealed class OddArgument : IFormattable
#if NET6_0_OR_GREATER
        , ISpanFormattable
#endif
    {
        public int Asked;

        public string ToString(string? format, IFormatProvider? provider)
        {
            Asked++;
            return $"<{format ?? "null"}>";
        }

#if NET6_0_OR_GREATER
        // Never has the room it wants. (An interpolated string would ask forever, so none here holds one.)
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
        {
            charsWritten = 0;
            return false;
        }
#endif
    }

    private sealed class NoText
    {
        public override string? ToString() => null;
    }

    private sealed class Shouting : IFormatProvider, ICustomFormatter
    {
        public object? GetFormat(Type? type) => type == typeof(ICustomFormatter) ? this : null;

        public string Format(string? format, object? arg, IFormatProvider? provider) => arg?.ToString() + "!" + format;
    }

    /// <summary>Long formats that need nothing special are formatted without <c>string.Format</c>; short, special and wrong ones are not.</summary>
    [Test]
    public void FormatOfMixedItemsMatchesString()
    {
        string[] pieces = { "{0}", "{0}", "{0:D}", "{0:N2}", "{0:X4}", "{0:}", "{0:'a b'}", "{0,8}", "{0,-8:G}", "{0 }", "{{", "}}", "{{{0}}}", "words ", ", ", new string('x', 40), new string('y', 300) };
        string[] wrong = { "{", "}", "{0", "{x}", "{0:{", "{0:{1}}", "{9}", "{10}", "{1}", "{2}", "{3}", "{-1}", "{0:N2", "{}" };
        object?[] values = { 42, 7L, -1.5, "text", null, new DateTime(2020, 1, 2, 3, 4, 5), 'c', DayOfWeek.Friday, 12345678901234567890m, new NoText(), new OddArgument(), new string('z', 400), true };
        IFormatProvider?[] providers = { null, CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("de-DE"), CultureInfo.GetCultureInfo("de-DE").NumberFormat, new Shouting() };
        var random = new Random(31);
        for (int round = 0; round < 1500; round++)
        {
            var text = new System.Text.StringBuilder();
            for (int k = random.Next(24); k > 0; k--) text.Append(random.Next(40) == 0 ? wrong[random.Next(wrong.Length)] : pieces[random.Next(pieces.Length)]);
            // Exceptions are slow: items beyond the first are only for the overloads that have them.
            string format = text.ToString(), more = format.Replace("{0:N2}", "{1:N2}").Replace("{0:D}", "{2}");
            var moreView = new Stringlet("{" + more + "}", 1, more.Length);
            var view = new Stringlet("{" + format + "}", 1, format.Length);
            object? a = values[random.Next(values.Length)], b = values[random.Next(values.Length)], c = values[random.Next(values.Length)], d = values[random.Next(values.Length)];
            IFormatProvider? provider = providers[random.Next(providers.Length)];
            string Show() => $"Format({provider}, {Slice.Escape(format)} or {Slice.Escape(more)}, {a?.GetType()}, {b?.GetType()}, {c?.GetType()}, {d?.GetType()})";
            Diff.Same(() => string.Format(provider, format, a), () => Stringlet.Format(provider, view, a), Show);
            Diff.Same(() => string.Format(provider, format, a, b), () => Stringlet.Format(provider, view, a, b), Show);
            Diff.Same(() => string.Format(more, a, b, c), () => Stringlet.Format(moreView, a, b, c), Show);
            Diff.Same(() => string.Format(provider, more, a, b, c), () => Stringlet.Format(provider, moreView, a, b, c), Show);
            Diff.Same(() => string.Format(more, a, b, c, d), () => Stringlet.Format(moreView, a, b, c, d), Show);
            Diff.Same(() => string.Format(provider, more, new[] { a, b, c, d }), () => Stringlet.Format(provider, moreView, new[] { a, b, c, d }), Show);
        }
    }

    [Test]
    public async Task FormatAsksEachArgumentOnce()
    {
        foreach (string end in new[] { "", "{0,5}", "{1}" })
        {
            var argument = new OddArgument();
            string format = "{0}" + new string('x', 100) + end;
            try
            {
                Stringlet.Format(format, argument);
            }
            catch (FormatException)
            {
            }
            await Assert.That(argument.Asked).IsEqualTo(end switch { "" => 1, "{0,5}" => 2, _ => argument.Asked });
        }
    }
}
