using System.Collections.Generic;
using System.Text;
using CsCheck;

namespace Stringlets.Tests;

/// <summary>Searching, comparing and ignore-case Replace on the builders (spec: stringlet-builder, "Searching a builder").</summary>
public class BuilderSearchTests
{
    private const StringComparison Ordinal = StringComparison.Ordinal;
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;

    private static StringletBuilder Segmented(params string[] pieces)
    {
        var builder = new StringletBuilder();
        foreach (string piece in pieces) builder.Append((Stringlet)piece);
        return builder;
    }

    [Test]
    public async Task OrdinalByDefault()
    {
        StringletBuilder b = Segmented("Hello, ", "World");
        await Assert.That(b.Contains("World") && !b.Contains("world") && b.Contains("world", IgnoreCase)).IsTrue();
        await Assert.That(b.IndexOf("o, W")).IsEqualTo(4); // spans the segment boundary
        await Assert.That(b.IndexOf("O", IgnoreCase)).IsEqualTo(4);
        await Assert.That(b.IndexOf('o', 5)).IsEqualTo(8);
        await Assert.That(b.LastIndexOf("o")).IsEqualTo(8);
        await Assert.That(b.LastIndexOf('l')).IsEqualTo(10);
        await Assert.That(b.LastIndexOf("L", 9, IgnoreCase)).IsEqualTo(3);
        await Assert.That(b.StartsWith("hello", IgnoreCase) && !b.StartsWith("hello")).IsTrue();
        await Assert.That(b.EndsWith(", world", IgnoreCase) && b.EndsWith("World")).IsTrue();
        await Assert.That(b.Equals("HELLO, WORLD", IgnoreCase) && !b.Equals("HELLO, WORLD", Ordinal)).IsTrue();
        await Assert.That(b.Contains('W') && !b.Contains('w')).IsTrue();
    }

    [Test]
    public async Task EmptyValues()
    {
        StringletBuilder b = Segmented("ab", "c");
        await Assert.That(b.IndexOf("")).IsEqualTo(0);
        await Assert.That(b.IndexOf("", 2)).IsEqualTo(2);
        await Assert.That(b.LastIndexOf("")).IsEqualTo(3);
        await Assert.That(b.LastIndexOf("", 1)).IsEqualTo(2);
        await Assert.That(b.StartsWith("") && b.EndsWith("") && b.Contains("")).IsTrue();
        var empty = new StringletBuilder();
        await Assert.That(empty.Equals("", Ordinal) && empty.IndexOf("") == 0 && empty.LastIndexOf("") == 0 && empty.LastIndexOf('a') == -1).IsTrue();
    }

    [Test]
    public async Task Arguments()
    {
        StringletBuilder b = Segmented("abc");
        await Assert.That(Assert.Throws<ArgumentException>(() => b.Contains("a", StringComparison.CurrentCultureIgnoreCase)).ParamName).IsEqualTo("comparisonType");
        await Assert.That(Assert.Throws<ArgumentException>(() => b.IndexOf("a", (StringComparison)99)).ParamName).IsEqualTo("comparisonType");
        await Assert.That(Assert.Throws<ArgumentException>(() => b.Equals("abc", StringComparison.InvariantCulture)).ParamName).IsEqualTo("comparisonType");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => b.IndexOf(default(Stringlet))).ParamName).IsEqualTo("value");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => b.StartsWith(default(Stringlet))).ParamName).IsEqualTo("value");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => b.Replace(default, "x", IgnoreCase)).ParamName).IsEqualTo("oldValue");
        await Assert.That(Assert.Throws<ArgumentException>(() => b.Replace("", "x", IgnoreCase)).ParamName).IsEqualTo("oldValue");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => b.IndexOf("a", 4)).ParamName).IsEqualTo("startIndex");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => b.LastIndexOf("a", 4)).ParamName).IsEqualTo("startIndex");
        await Assert.That(b.Equals(default(Stringlet), Ordinal)).IsFalse();
        await Assert.That(new StringletBuilder().Equals(default(Stringlet), Ordinal)).IsFalse();
    }

    [Test]
    public async Task ReplaceIgnoringCase()
    {
        StringletBuilder b = Segmented("Error: ", "ERROR and error");
        b.Replace("error", "warning", IgnoreCase);
        await Assert.That(b.ToString()).IsEqualTo("warning: warning and warning");
        b.Replace("WARNING", "", 0, 9, IgnoreCase);
        await Assert.That(b.ToString()).IsEqualTo(": warning and warning");

        var v = new ValueStringletBuilder(stackalloc char[4]);
        v.Append("Tab\tTAB\ttab");
        v.Replace("tab", "x", IgnoreCase);
        string text = v.ToString();
        v.Dispose();
        await Assert.That(text).IsEqualTo("x\tx\tx");
    }

    [Test]
    public async Task ReplaceKeepsUnmatchedTextReferenced()
    {
        string source = new('k', 200);
        var b = new StringletBuilder();
        b.Append((Stringlet)source).Append("NEEDLE");
        b.Replace("needle", "pin", IgnoreCase);
        await Assert.That(b.ToString()).IsEqualTo(source + "pin");
        bool referenced = false;
        foreach (ReadOnlyMemory<char> chunk in b.GetChunks())
        {
            if (System.Runtime.InteropServices.MemoryMarshal.TryGetString(chunk, out string? s, out _, out _) && ReferenceEquals(s, source)) referenced = true;
        }
        await Assert.That(referenced).IsTrue();
    }

    [Test]
    public async Task ValueBuilderScenarios()
    {
        var v = new ValueStringletBuilder(stackalloc char[8]);
        v.Append("Hello, World");
        bool ok = v.Contains("WORLD", IgnoreCase) && !v.Contains("WORLD") && v.IndexOf("o", 5, Ordinal) == 8 && v.LastIndexOf("") == 12 &&
            v.StartsWith("HELLO", IgnoreCase) && v.EndsWith("World") && v.Equals("hello, world", IgnoreCase) && !v.Equals(default(Stringlet), Ordinal) &&
            v.IndexOf('W') == 7 && v.LastIndexOf('o', 7) == 4 && v.Contains('!') == false;
        v.Dispose();
        await Assert.That(ok).IsTrue();
    }

    // --- Differential: both builders against the string members of the same text (.NET 11 semantics) ---

    // Letters whose case pairs are ASCII, non-ASCII and absent (ß), plus a surrogate pair.
    private static readonly Gen<char> Letter = Gen.Char["aAbBéÉßΣσς\uD801\uDC00\uDC28 "];
    private static readonly Gen<string> Piece = Gen.String[Letter, 0, 12];

    internal static string Expect(Func<object> action)
    {
        try
        {
            return "value " + Convert.ToString(action(), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (ArgumentException e)
        {
            return $"{e.GetType().Name}({e.ParamName})";
        }
    }

    /// <summary><c>string.LastIndexOf(value, startIndex, comparison)</c> as .NET 11 defines it, on every runtime.</summary>
    internal static int ModelLastIndexOf(string text, string value, int startIndex, StringComparison comparison)
    {
#if NETFRAMEWORK
        // .NET Framework's empty-value results differ; .NET Core returns the position after the searched region.
        if (value.Length == 0)
        {
            if (text.Length == 0 && (startIndex == -1 || startIndex == 0)) return 0;
            if ((uint)startIndex > (uint)text.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));
            return startIndex == text.Length ? text.Length : startIndex + 1;
        }
#endif
        return text.LastIndexOf(value, startIndex, comparison);
    }

    internal static string ModelReplace(string text, string oldValue, string newValue, int startIndex, int count, StringComparison comparison)
    {
        if (oldValue is null) throw new ArgumentNullException(nameof(oldValue));
        if (oldValue.Length == 0) throw new ArgumentException("The value cannot be empty.", nameof(oldValue));
        if ((uint)startIndex > (uint)text.Length) throw new ArgumentOutOfRangeException(nameof(startIndex));
        if (count < 0 || startIndex > text.Length - count) throw new ArgumentOutOfRangeException(nameof(count));
        var result = new StringBuilder(text.Substring(0, startIndex));
        string range = text.Substring(startIndex, count);
        int position = 0;
        for (int found; (found = range.IndexOf(oldValue, position, comparison)) >= 0; position = found + oldValue.Length)
        {
            result.Append(range, position, found - position).Append(newValue);
        }
        return result.Append(range, position, range.Length - position).Append(text, startIndex + count, text.Length - startIndex - count).ToString();
    }

    private sealed record Case(string[] Pieces, string Value, int Start, bool IgnoreCase)
    {
        public string Text => string.Concat(Pieces);
        public StringComparison Comparison => IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        public override string ToString() => $"[{string.Join("|", Pieces.Select(Slice.Escape))}] value={Slice.Escape(Value)} start={Start} {Comparison}";
    }

    private static readonly Gen<Case> Cases =
        from pieces in Piece.Array[0, 5]
        let text = string.Concat(pieces)
        from value in Gen.OneOf(
            Piece.Select(p => p.Length > 3 ? p.Substring(0, 3) : p),
            Gen.Int[0, text.Length].SelectMany(a => Gen.Int[0, Math.Min(6, text.Length - a)].Select(n => text.Substring(a, n))),
            Gen.Int[0, text.Length].SelectMany(a => Gen.Int[0, Math.Min(6, text.Length - a)].Select(n => text.Substring(a, n).ToUpperInvariant())))
        from start in Gen.Int[-2, text.Length + 1]
        from ignoreCase in Gen.Bool
        select new Case(pieces, value, start, ignoreCase);

    [Test]
    public void StringletBuilderMatchesString() => Cases.Sample(c =>
    {
        string text = c.Text;
        StringletBuilder b = Segmented(c.Pieces);
        StringComparison cmp = c.Comparison;
        Check(c, "IndexOf", Expect(() => text.IndexOf(c.Value, c.Start, cmp)), Expect(() => b.IndexOf(c.Value, c.Start, cmp)));
        Check(c, "IndexOf(all)", Expect(() => text.IndexOf(c.Value, cmp)), Expect(() => b.IndexOf(c.Value, cmp)));
        Check(c, "LastIndexOf", Expect(() => ModelLastIndexOf(text, c.Value, c.Start, cmp)), Expect(() => b.LastIndexOf(c.Value, c.Start, cmp)));
        Check(c, "LastIndexOf(all)", Expect(() => ModelLastIndexOf(text, c.Value, text.Length - 1, cmp)), Expect(() => b.LastIndexOf(c.Value, cmp)));
        Check(c, "Contains", Expect(() => text.IndexOf(c.Value, cmp) >= 0), Expect(() => b.Contains(c.Value, cmp)));
        Check(c, "StartsWith", Expect(() => text.StartsWith(c.Value, cmp)), Expect(() => b.StartsWith(c.Value, cmp)));
        Check(c, "EndsWith", Expect(() => text.EndsWith(c.Value, cmp)), Expect(() => b.EndsWith(c.Value, cmp)));
        Check(c, "Equals", Expect(() => string.Equals(text, c.Value, cmp)), Expect(() => b.Equals(c.Value, cmp)));
        if (c.Value.Length > 0)
        {
            char ch = c.Value[0];
            Check(c, "IndexOf(char)", Expect(() => text.IndexOf(ch, c.Start)), Expect(() => b.IndexOf(ch, c.Start)));
            Check(c, "LastIndexOf(char)", Expect(() => text.LastIndexOf(ch, c.Start)), Expect(() => b.LastIndexOf(ch, c.Start)));
            int count = Math.Max(0, text.Length - Math.Max(0, c.Start));
            string expected = Expect(() => ModelReplace(text, c.Value, "<>", c.Start, count, cmp));
            string actual = Expect(() => Segmented(c.Pieces).Replace(c.Value, "<>", c.Start, count, cmp).ToString());
            Check(c, "Replace", expected, actual);
        }
    }, iter: 20000);

    [Test]
    public void ValueStringletBuilderMatchesString() => Cases.Sample(c =>
    {
        string text = c.Text;
        StringComparison cmp = c.Comparison;
        var v = new ValueStringletBuilder(stackalloc char[4]);
        try
        {
            v.Append(text);
            Check(c, "IndexOf", Expect(() => text.IndexOf(c.Value, c.Start, cmp)), Run(ref v, (ref ValueStringletBuilder b) => b.IndexOf(c.Value, c.Start, cmp)));
            Check(c, "LastIndexOf", Expect(() => ModelLastIndexOf(text, c.Value, c.Start, cmp)), Run(ref v, (ref ValueStringletBuilder b) => b.LastIndexOf(c.Value, c.Start, cmp)));
            Check(c, "LastIndexOf(all)", Expect(() => ModelLastIndexOf(text, c.Value, text.Length - 1, cmp)), Run(ref v, (ref ValueStringletBuilder b) => b.LastIndexOf(c.Value, cmp)));
            Check(c, "Contains", Expect(() => text.IndexOf(c.Value, cmp) >= 0), Run(ref v, (ref ValueStringletBuilder b) => b.Contains(c.Value, cmp)));
            Check(c, "StartsWith", Expect(() => text.StartsWith(c.Value, cmp)), Run(ref v, (ref ValueStringletBuilder b) => b.StartsWith(c.Value, cmp)));
            Check(c, "EndsWith", Expect(() => text.EndsWith(c.Value, cmp)), Run(ref v, (ref ValueStringletBuilder b) => b.EndsWith(c.Value, cmp)));
            Check(c, "Equals", Expect(() => string.Equals(text, c.Value, cmp)), Run(ref v, (ref ValueStringletBuilder b) => b.Equals(c.Value, cmp)));
            if (c.Value.Length > 0)
            {
                char ch = c.Value[0];
                Check(c, "IndexOf(char)", Expect(() => text.IndexOf(ch, c.Start)), Run(ref v, (ref ValueStringletBuilder b) => b.IndexOf(ch, c.Start)));
                Check(c, "LastIndexOf(char)", Expect(() => text.LastIndexOf(ch, c.Start)), Run(ref v, (ref ValueStringletBuilder b) => b.LastIndexOf(ch, c.Start)));
                int count = Math.Max(0, text.Length - Math.Max(0, c.Start));
                string expected = Expect(() => ModelReplace(text, c.Value, "<>", c.Start, count, cmp));
                Check(c, "Replace", expected, Run(ref v, (ref ValueStringletBuilder b) => { b.Replace(c.Value, "<>", c.Start, count, cmp); return b.ToString(); }));
            }
        }
        finally
        {
            v.Dispose();
        }
    }, iter: 20000);

    private delegate object ValueQuery(ref ValueStringletBuilder builder);

    private static string Run(ref ValueStringletBuilder builder, ValueQuery query)
    {
        try
        {
            return "value " + Convert.ToString(query(ref builder), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (ArgumentException e)
        {
            return $"{e.GetType().Name}({e.ParamName})";
        }
    }

    private static void Check(Case c, string member, string expected, string actual)
    {
#if NETFRAMEWORK
        // .NET Framework names other parameters in some argument exceptions; compare only that both threw.
        static bool Threw(string outcome) => !outcome.StartsWith("value ", StringComparison.Ordinal);
        if (Threw(expected) && Threw(actual)) return;
#endif
        if (expected != actual) throw new InvalidOperationException($"{member} {c}: string {expected}, builder {actual}");
    }
}
