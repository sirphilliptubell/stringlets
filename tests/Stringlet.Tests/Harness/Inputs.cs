using System;
using System.Linq;
using CsCheck;

namespace Stringlets.Tests;

/// <summary>A region of a source string: the system under test is <c>new Stringlet(Source, Start, Length)</c>, the oracle is <c>Source.Substring(Start, Length)</c>.</summary>
internal sealed record Slice(string Source, int Start, int Length)
{
    public string Str => Source.Substring(Start, Length);

    public Stringlet View => new(Source, Start, Length);

    public override string ToString() => $"Slice({Escape(Source)}, {Start}, {Length}) = {Escape(Str)}";

    public static string Escape(string? s) => s is null ? "null" : "\"" + string.Concat(s.Select(c => c < 0x20 || c > 0x7E ? $"\\u{(int)c:X4}" : c.ToString())) + "\"";
}

internal static class Inputs
{
    /// <summary>Characters chosen to stress culture rules, white-space, surrogates, ignorable characters and line terminators.</summary>
    public const string Alphabet = "aAbBcCxX iI\u0130\u0131\t\r\n\0\u00AD,;-\u0301\u00E9e\uD83D\uDE00\u2028\u0085\f\u00A0ss\u00DF";

    public static readonly Gen<char> Char = Gen.Char[Alphabet];

    public static readonly Gen<string> Text = Gen.String[Char, 0, 20];

    public static readonly Gen<string> ShortText = Gen.String[Char, 0, 3];

    /// <summary>A slice taken from the middle of a larger string, so out-of-view characters exist on both sides.</summary>
    public static readonly Gen<Slice> Slice =
        Gen.Select(Text, Text, Text).Select((pre, mid, post) => new Slice(pre + mid + post, pre.Length, mid.Length));

    /// <summary>A needle that is either random or taken from the slice itself (so matches are common).</summary>
    public static Gen<string> NeedleFor(Slice s) =>
        Gen.OneOf(
            ShortText,
            Gen.Int[0, s.Length].SelectMany(a => Gen.Int[0, Math.Min(4, s.Length - a)].Select(b => s.Str.Substring(a, b))));

    public static readonly Gen<int> Index = Gen.Int[-2, 24];

    public static readonly Gen<StringComparison> Comparison = Gen.Int[0, 6].Select(i => (StringComparison)i);
}
