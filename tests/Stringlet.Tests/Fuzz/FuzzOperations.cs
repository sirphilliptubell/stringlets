using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

/// <summary>One call, on a string and on a view of the same text.</summary>
internal sealed record FuzzOperation(string Name, Func<FuzzCase, object?> OnString, Func<FuzzCase, object?> OnStringlet)
{
    /// <summary>
    /// Whether .NET's own search has the bug described at <see cref="Diff.Retries"/>. No other operation may give a result that
    /// changes when the call is repeated.
    /// </summary>
    public bool SearchesBackByCulture { get; init; }

    /// <summary>Whether <see cref="TestCultures.StringMisorders"/> applies.</summary>
    public bool Orders { get; init; }
}

/// <summary>
/// The operations that are fuzzed: the members of string, then members only Stringlet has, against the same written with string.
/// Without: parsing, regular expressions, the dictionary, the pool, and on .NET Framework, whose string has no such method,
/// Replace by culture.
/// </summary>
internal static class FuzzOperations
{
    public static readonly FuzzOperation[] All = Build().ToArray();

    private static object Pieces(IEnumerable<Stringlet> pieces) => pieces.Select(piece => piece.ToString()).ToArray();

    private static bool IsOrdinal(FuzzCase c) => c.Comparison is StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase;

    /// <summary>The comparison, or one of the two that the members only Stringlet has accept.</summary>
    private static StringComparison Ordinal(FuzzCase c) => IsOrdinal(c) ? c.Comparison : c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static IEnumerable<FuzzOperation> Build()
    {
        static FuzzOperation Op(string name, Func<FuzzCase, object?> onString, Func<FuzzCase, object?> onStringlet) => new(name, onString, onStringlet);

        // Search
        yield return Op("IndexOf(C)", c => c.S.IndexOf(c.C), c => c.SV.IndexOf(c.C));
        yield return Op("IndexOf(C, I)", c => c.S.IndexOf(c.C, c.I), c => c.SV.IndexOf(c.C, c.I));
        yield return Op("IndexOf(C, I, Forward)", c => c.S.IndexOf(c.C, c.I, c.Forward), c => c.SV.IndexOf(c.C, c.I, c.Forward));
        yield return Op("IndexOf(C, comparison)", c => c.S.IndexOf(c.C, c.Comparison), c => c.SV.IndexOf(c.C, c.Comparison));
        yield return Op("IndexOf(needle)", c => c.S.IndexOf(c.N), c => c.SV.IndexOf(c.NV));
        yield return Op("IndexOf(needle, I, Forward)", c => c.S.IndexOf(c.N, c.I, c.Forward), c => c.SV.IndexOf(c.NV, c.I, c.Forward));
        yield return Op("IndexOf(needle, comparison)", c => c.S.IndexOf(c.N, c.Comparison), c => c.SV.IndexOf(c.NV, c.Comparison));
        yield return Op("IndexOf(needle, Ordinal)", c => c.S.IndexOf(c.N, StringComparison.Ordinal), c => c.SV.IndexOf(c.NV, StringComparison.Ordinal));
        yield return Op("IndexOf(needle, OrdinalIgnoreCase)", c => c.S.IndexOf(c.N, StringComparison.OrdinalIgnoreCase), c => c.SV.IndexOf(c.NV, StringComparison.OrdinalIgnoreCase));
        yield return Op("IndexOf(needle, I, comparison)", c => c.S.IndexOf(c.N, c.I, c.Comparison), c => c.SV.IndexOf(c.NV, c.I, c.Comparison));
        yield return Op("IndexOf(needle, I, Forward, comparison)", c => c.S.IndexOf(c.N, c.I, c.Forward, c.Comparison), c => c.SV.IndexOf(c.NV, c.I, c.Forward, c.Comparison));
        yield return Op("IndexOfAny(set)", c => c.S.IndexOfAny(c.Set), c => c.SV.IndexOfAny(c.Set));
        yield return Op("IndexOfAny(set, I, Forward)", c => c.S.IndexOfAny(c.Set, c.I, c.Forward), c => c.SV.IndexOfAny(c.Set, c.I, c.Forward));
        yield return Op("LastIndexOf(C)", c => c.S.LastIndexOf(c.C), c => c.SV.LastIndexOf(c.C));
        yield return Op("LastIndexOf(C, I, Backward)", c => c.S.LastIndexOf(c.C, c.I, c.Backward), c => c.SV.LastIndexOf(c.C, c.I, c.Backward));
        yield return Op("LastIndexOfAny(set)", c => c.S.LastIndexOfAny(c.Set), c => c.SV.LastIndexOfAny(c.Set));
        yield return Op("LastIndexOfAny(set, I, Backward)", c => c.S.LastIndexOfAny(c.Set, c.I, c.Backward), c => c.SV.LastIndexOfAny(c.Set, c.I, c.Backward));
        yield return Op("LastIndexOf(needle)", c => c.S.LastIndexOf(c.N), c => c.SV.LastIndexOf(c.NV)) with { SearchesBackByCulture = true };
        yield return Op("LastIndexOf(needle, I, Backward)", c => c.S.LastIndexOf(c.N, c.I, c.Backward), c => c.SV.LastIndexOf(c.NV, c.I, c.Backward)) with { SearchesBackByCulture = true };
        yield return Op("LastIndexOf(needle, comparison)", c => c.S.LastIndexOf(c.N, c.Comparison), c => c.SV.LastIndexOf(c.NV, c.Comparison)) with { SearchesBackByCulture = true };
        yield return Op("LastIndexOf(needle, I, Backward, comparison)", c => c.S.LastIndexOf(c.N, c.I, c.Backward, c.Comparison), c => c.SV.LastIndexOf(c.NV, c.I, c.Backward, c.Comparison)) with { SearchesBackByCulture = true };
        yield return Op("LastIndexOf(needle, Ordinal)", c => c.S.LastIndexOf(c.N, StringComparison.Ordinal), c => c.SV.LastIndexOf(c.NV, StringComparison.Ordinal));
        yield return Op("LastIndexOf(needle, OrdinalIgnoreCase)", c => c.S.LastIndexOf(c.N, StringComparison.OrdinalIgnoreCase), c => c.SV.LastIndexOf(c.NV, StringComparison.OrdinalIgnoreCase));
        yield return Op("Contains(C)", c => c.S.Contains(c.C), c => c.SV.Contains(c.C));
        yield return Op("Contains(needle)", c => c.S.Contains(c.N), c => c.SV.Contains(c.NV));
        yield return Op("Contains(needle, comparison)", c => c.S.Contains(c.N, c.Comparison), c => c.SV.Contains(c.NV, c.Comparison));
        yield return Op("StartsWith(C)", c => c.S.StartsWith(c.C), c => c.SV.StartsWith(c.C));
        yield return Op("EndsWith(C)", c => c.S.EndsWith(c.C), c => c.SV.EndsWith(c.C));
        yield return Op("StartsWith(needle, comparison)", c => c.S.StartsWith(c.N, c.Comparison), c => c.SV.StartsWith(c.NV, c.Comparison));
        yield return Op("StartsWith(other, comparison)", c => c.S.StartsWith(c.O, c.Comparison), c => c.SV.StartsWith(c.OV, c.Comparison));
        yield return Op("StartsWith(needle, ignoreCase, culture)", c => c.S.StartsWith(c.N, c.IgnoreCase, c.Culture), c => c.SV.StartsWith(c.NV, c.IgnoreCase, c.Culture));
        yield return Op("EndsWith(needle, comparison)", c => c.S.EndsWith(c.N, c.Comparison), c => c.SV.EndsWith(c.NV, c.Comparison));
        yield return Op("EndsWith(other, comparison)", c => c.S.EndsWith(c.O, c.Comparison), c => c.SV.EndsWith(c.OV, c.Comparison));
        yield return Op("EndsWith(needle, ignoreCase, culture)", c => c.S.EndsWith(c.N, c.IgnoreCase, c.Culture), c => c.SV.EndsWith(c.NV, c.IgnoreCase, c.Culture));

        // Equality, order and hashes
        yield return Op("Equals(other)", c => c.S.Equals(c.O), c => c.SV.Equals(c.OV));
        yield return Op("Equals(other, comparison)", c => c.S.Equals(c.O, c.Comparison), c => c.SV.Equals(c.OV, c.Comparison));
        yield return Op("Equals(other, OrdinalIgnoreCase)", c => c.S.Equals(c.O, StringComparison.OrdinalIgnoreCase), c => c.SV.Equals(c.OV, StringComparison.OrdinalIgnoreCase));
        yield return Op("GetHashCode()", c => c.S.GetHashCode(), c => c.SV.GetHashCode());
        yield return Op("StringComparer.OrdinalIgnoreCase.GetHashCode", c => StringComparer.OrdinalIgnoreCase.GetHashCode(c.S), c => StringletComparer.OrdinalIgnoreCase.GetHashCode(c.SV));
        yield return Op("CompareTo(other)", c => Math.Sign(c.S.CompareTo(c.O)), c => Math.Sign(c.SV.CompareTo(c.OV)));
        yield return Op("Compare(other, comparison)", c => Math.Sign(string.Compare(c.S, c.O, c.Comparison)), c => Math.Sign(Stringlet.Compare(c.SV, c.OV, c.Comparison))) with { Orders = true };
        yield return Op("Compare(other, ignoreCase, culture)", c => Math.Sign(string.Compare(c.S, c.O, c.IgnoreCase, c.Culture)), c => Math.Sign(Stringlet.Compare(c.SV, c.OV, c.IgnoreCase, c.Culture)));
        yield return Op("Compare(other, culture, options)", c => Math.Sign(string.Compare(c.S, c.O, c.Culture, c.CompareOptions)), c => Math.Sign(Stringlet.Compare(c.SV, c.OV, c.Culture, c.CompareOptions)));
        yield return Op("Compare(I, other, J, Forward, comparison)", c => Math.Sign(string.Compare(c.S, c.I, c.O, c.J, c.Forward, c.Comparison)), c => Math.Sign(Stringlet.Compare(c.SV, c.I, c.OV, c.J, c.Forward, c.Comparison))) with { Orders = true };
        yield return Op("Compare(I, other, J, Forward, ignoreCase, culture)", c => Math.Sign(string.Compare(c.S, c.I, c.O, c.J, c.Forward, c.IgnoreCase, c.Culture)), c => Math.Sign(Stringlet.Compare(c.SV, c.I, c.OV, c.J, c.Forward, c.IgnoreCase, c.Culture)));
        yield return Op("CompareOrdinal(other)", c => Math.Sign(string.CompareOrdinal(c.S, c.O)), c => Math.Sign(Stringlet.CompareOrdinal(c.SV, c.OV)));
        yield return Op("CompareOrdinal(I, other, J, Forward)", c => Math.Sign(string.CompareOrdinal(c.S, c.I, c.O, c.J, c.Forward)), c => Math.Sign(Stringlet.CompareOrdinal(c.SV, c.I, c.OV, c.J, c.Forward)));

        // Split
        yield return Op("Split(C, options)", c => c.S.Split(c.C, c.Options), c => c.SV.Split(c.C, c.Options));
        yield return Op("Split(C, count, options)", c => c.S.Split(c.C, c.Count, c.Options), c => c.SV.Split(c.C, c.Count, c.Options));
        yield return Op("Split(set)", c => c.S.Split(c.Set), c => c.SV.Split(c.Set));
        yield return Op("Split(set, options)", c => c.S.Split(c.Set, c.Options), c => c.SV.Split(c.Set, c.Options));
        yield return Op("Split(set, count, options)", c => c.S.Split(c.Set, c.Count, c.Options), c => c.SV.Split(c.Set, c.Count, c.Options));
        yield return Op("Split(needle, options)", c => c.S.Split(c.N, c.Options), c => c.SV.Split(c.NV, c.Options));
        yield return Op("Split(needle, count, options)", c => c.S.Split(c.N, c.Count, c.Options), c => c.SV.Split(c.NV, c.Count, c.Options));
        yield return Op("Split(separators, options)", c => c.S.Split(c.Separators!, c.Options), c => c.SV.Split(c.Separators, c.Options));
        yield return Op("Split(separators, count, options)", c => c.S.Split(c.Separators!, c.Count, c.Options), c => c.SV.Split(c.Separators, c.Count, c.Options));
        yield return Op("EnumerateSplit(C, options)", c => c.S.Split(c.C, c.Options), c => Pieces(c.SV.EnumerateSplit(c.C, c.Options)));
        yield return Op("EnumerateSplit(C, count, options)", c => c.S.Split(c.C, c.Count, c.Options), c => Pieces(c.SV.EnumerateSplit(c.C, c.Count, c.Options)));
        yield return Op("EnumerateSplit(set, count, options)", c => c.S.Split(c.Set, c.Count, c.Options), c => Pieces(c.SV.EnumerateSplit(c.Set, c.Count, c.Options)));
        yield return Op("EnumerateSplit(needle, count, options)", c => c.S.Split(c.N, c.Count, c.Options), c => Pieces(c.SV.EnumerateSplit(c.NV, c.Count, c.Options)));
        yield return Op("EnumerateSplit(separators, count, options)", c => c.S.Split(c.Separators!, c.Count, c.Options), c => Pieces(c.SV.EnumerateSplit(c.Separators, c.Count, c.Options)));

        // Change
        yield return Op("Replace(C, D)", c => c.S.Replace(c.C, c.D), c => c.SV.Replace(c.C, c.D));
        yield return Op("Replace(needle, replacement)", c => c.S.Replace(c.N, c.R), c => c.SV.Replace(c.NV, c.RV));
        yield return Op("Replace(needle, replacement, ordinal)", c => c.S.Replace(c.N, c.R, Ordinal(c)), c => c.SV.Replace(c.NV, c.RV, Ordinal(c)));
#if !NETFRAMEWORK
        yield return Op("Replace(needle, replacement, comparison)", c => c.S.Replace(c.N, c.R, c.Comparison), c => c.SV.Replace(c.NV, c.RV, c.Comparison));
        yield return Op("Replace(needle, replacement, ignoreCase, culture)", c => c.S.Replace(c.N, c.R, c.IgnoreCase, c.Culture), c => c.SV.Replace(c.NV, c.RV, c.IgnoreCase, c.Culture));
        yield return Op("ReplaceLineEndings()", c => c.S.ReplaceLineEndings(), c => c.SV.ReplaceLineEndings());
        yield return Op("ReplaceLineEndings(replacement)", c => c.S.ReplaceLineEndings(c.R), c => c.SV.ReplaceLineEndings(c.RV));
        yield return Op("GetHashCode(comparison)", c => c.S.GetHashCode(c.Comparison), c => c.SV.GetHashCode(c.Comparison));
        yield return Op("EnumerateLines()", c => Lines(c.S), c => Pieces(c.SV.EnumerateLines()));
#endif
        yield return Op("ToUpper(culture)", c => c.S.ToUpper(c.Culture!), c => c.SV.ToUpper(c.Culture!));
        yield return Op("ToLower(culture)", c => c.S.ToLower(c.Culture!), c => c.SV.ToLower(c.Culture!));
        yield return Op("ToUpper()", c => c.S.ToUpper(), c => c.SV.ToUpper());
        yield return Op("ToLower()", c => c.S.ToLower(), c => c.SV.ToLower());
        yield return Op("ToUpperInvariant()", c => c.S.ToUpperInvariant(), c => c.SV.ToUpperInvariant());
        yield return Op("ToLowerInvariant()", c => c.S.ToLowerInvariant(), c => c.SV.ToLowerInvariant());
        yield return Op("Normalize(form)", c => c.S.Normalize(c.Form), c => c.SV.Normalize(c.Form));
        yield return Op("IsNormalized(form)", c => c.S.IsNormalized(c.Form), c => c.SV.IsNormalized(c.Form));
        yield return Op("Trim()", c => c.S.Trim(), c => c.SV.Trim());
        yield return Op("TrimStart()", c => c.S.TrimStart(), c => c.SV.TrimStart());
        yield return Op("TrimEnd()", c => c.S.TrimEnd(), c => c.SV.TrimEnd());
        yield return Op("Trim(C)", c => c.S.Trim(c.C), c => c.SV.Trim(c.C));
        yield return Op("Trim(set)", c => c.S.Trim(c.Set), c => c.SV.Trim(c.Set));
        yield return Op("TrimStart(set)", c => c.S.TrimStart(c.Set), c => c.SV.TrimStart(c.Set));
        yield return Op("TrimEnd(set)", c => c.S.TrimEnd(c.Set), c => c.SV.TrimEnd(c.Set));
        yield return Op("PadLeft(I + J, C)", c => c.S.PadLeft(c.I + c.J, c.C), c => c.SV.PadLeft(c.I + c.J, c.C));
        yield return Op("PadRight(I + J, C)", c => c.S.PadRight(c.I + c.J, c.C), c => c.SV.PadRight(c.I + c.J, c.C));
        yield return Op("Insert(I, replacement)", c => c.S.Insert(c.I, c.R), c => c.SV.Insert(c.I, c.RV));
        yield return Op("Remove(I)", c => c.S.Remove(c.I), c => c.SV.Remove(c.I));
        yield return Op("Remove(I, Forward)", c => c.S.Remove(c.I, c.Forward), c => c.SV.Remove(c.I, c.Forward));
        yield return Op("Substring(I)", c => c.S.Substring(c.I), c => c.SV.Substring(c.I));
        yield return Op("Substring(I, Forward)", c => c.S.Substring(c.I, c.Forward), c => c.SV.Substring(c.I, c.Forward));
        yield return Op("ToCharArray()", c => c.S.ToCharArray(), c => c.SV.ToCharArray());
        yield return Op("ToCharArray(I, Forward)", c => c.S.ToCharArray(c.I, c.Forward), c => c.SV.ToCharArray(c.I, c.Forward));
        yield return Op("IsNullOrWhiteSpace", c => string.IsNullOrWhiteSpace(c.S), c => Stringlet.IsNullOrWhiteSpace(c.SV));
        yield return Op("Concat(text, needle, other, replacement)", c => string.Concat(c.S, c.N, c.O, c.R), c => Stringlet.Concat(c.SV, c.NV, c.OV, c.RV));
        yield return Op("Join(needle, [text, replacement, other])", c => string.Join(c.N, new[] { c.S, c.R, c.O }), c => Stringlet.Join(c.NV, new[] { c.SV, c.RV, c.OV }));
        yield return Op("Format", c => string.Format(CultureInfo.InvariantCulture, "{0}|{1,40}|{2,-40}|{0}", c.S, c.N, c.R), c => Stringlet.Format(CultureInfo.InvariantCulture, "{0}|{1,40}|{2,-40}|{0}", c.SV, c.NV, c.RV));

        // UTF-8 and the builder
        yield return Op("ToUtf8Bytes()", c => Hex(Encoding.UTF8.GetBytes(c.S)), c => Hex(c.SV.ToUtf8Bytes()));
        yield return Op("GetUtf8ByteCount()", c => Encoding.UTF8.GetByteCount(c.S), c => c.SV.GetUtf8ByteCount());
        yield return Op("builder.ToString()", c => string.Concat(c.S, c.N, c.C.ToString(), c.O), c => Built(c, builder => builder.ToString()));
        yield return Op("builder.ToUtf8Bytes()", c => Hex(Encoding.UTF8.GetBytes(string.Concat(c.S, c.N, c.C.ToString(), c.O))), c => Built(c, builder => Hex(builder.ToUtf8Bytes())));

        // Only on Stringlet
        yield return Op("TrySplitFirst(needle, ordinal)", c => Around(c.S, c.N, c.S.IndexOf(c.N, Ordinal(c))), c => c.SV.TrySplitFirst(c.NV, Ordinal(c), out Stringlet before, out Stringlet after) ? Pieces([before, after]) : Pieces([before]));
        yield return Op("TrySplitLast(needle, ordinal)", c => c.N is "" ? "" : Around(c.S, c.N, c.S.LastIndexOf(c.N, Ordinal(c))), c => c.N is "" ? "" : c.SV.TrySplitLast(c.NV, Ordinal(c), out Stringlet before, out Stringlet after) ? Pieces([before, after]) : Pieces([before]));
        yield return Op("RemovePrefix(needle, ordinal)", c => c.S.StartsWith(c.N, Ordinal(c)) ? c.S.Substring(c.N.Length) : c.S, c => c.SV.RemovePrefix(c.NV, Ordinal(c)));
        yield return Op("RemoveSuffix(needle, ordinal)", c => c.S.EndsWith(c.N, Ordinal(c)) ? c.S.Substring(0, c.S.Length - c.N.Length) : c.S, c => c.SV.RemoveSuffix(c.NV, Ordinal(c)));
        yield return Op("EnumerateBetween(needle, replacement, ordinal)", Between, c => c.N is null or "" || c.R is null or "" ? "" : Pieces(c.SV.EnumerateBetween(c.NV, c.RV, Ordinal(c))));
        yield return Op("GetLinePosition()", LinePosition, c => $"{c.SV.GetLinePosition()} {c.SV.GetLineIndex()}");
    }

    private static string Hex(byte[] bytes) => BitConverter.ToString(bytes);

    private static object Built(FuzzCase c, Func<StringletBuilder, object> result)
    {
        using var builder = new StringletBuilder();
        builder.Append(c.SV).Append(c.NV).Append(c.C).Append(c.OV);
        return result(builder);
    }

    private static object Around(string text, string separator, int at) =>
        at >= 0 ? new[] { text.Substring(0, at), text.Substring(at + separator.Length) } : new[] { text };

    private static object Between(FuzzCase c)
    {
        if (c.N is null or "" || c.R is null or "") return "";
        var found = new List<string>();
        for (int from = 0; ;)
        {
            int left = c.S.IndexOf(c.N, from, Ordinal(c));
            if (left < 0) break;
            left += c.N.Length;
            int right = c.S.IndexOf(c.R, left, Ordinal(c));
            if (right < 0) break;
            found.Add(c.S.Substring(left, right - left));
            from = right + c.R.Length;
        }
        return found.ToArray();
    }

    private static object LinePosition(FuzzCase c)
    {
        string source = c.SV.OriginalString!;
        int start = c.SV.Start, line = 0, lineStart = 0;
        for (int i = 1; i <= start; i++)
        {
            if (source[i - 1] == '\n' || (source[i - 1] == '\r' && (i == source.Length || source[i] != '\n')))
            {
                line++;
                lineStart = i;
            }
        }
        return $"{(line, start - lineStart)} {line}";
    }

#if !NETFRAMEWORK
    private static string[] Lines(string text)
    {
        var lines = new List<string>();
        foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines()) lines.Add(line.ToString());
        return lines.ToArray();
    }
#endif
}

#if NETFRAMEWORK
/// <summary>Members string has on modern .NET, written with those it has on .NET Framework.</summary>
internal static class FrameworkStrings
{
    public static bool Contains(this string text, char value) => text.IndexOf(value) >= 0;

    public static bool Contains(this string text, string value, StringComparison comparison) => text.IndexOf(value, comparison) >= 0;

    public static int IndexOf(this string text, char value, StringComparison comparison) => text.IndexOf(value.ToString(), comparison);

    public static bool StartsWith(this string text, char value) => text.Length > 0 && text[0] == value;

    public static bool EndsWith(this string text, char value) => text.Length > 0 && text[text.Length - 1] == value;

    public static string[] Split(this string text, char separator, StringSplitOptions options) => text.Split([separator], options);

    public static string[] Split(this string text, char separator, int count, StringSplitOptions options) => text.Split([separator], count, options);

    public static string[] Split(this string text, string separator, StringSplitOptions options) => text.Split([separator], options);

    public static string[] Split(this string text, string separator, int count, StringSplitOptions options) => text.Split([separator], count, options);

    /// <summary>Only for the ordinal comparisons, where a match is as long as the text sought.</summary>
    public static string Replace(this string text, string oldValue, string newValue, StringComparison comparison)
    {
        if (oldValue is null) throw new ArgumentNullException(nameof(oldValue));
        if (oldValue.Length == 0) throw new ArgumentException("empty", nameof(oldValue));
        var result = new StringBuilder();
        int from = 0;
        for (int at; (at = text.IndexOf(oldValue, from, comparison)) >= 0; from = at + oldValue.Length) result.Append(text, from, at - from).Append(newValue);
        return result.Append(text, from, text.Length - from).ToString();
    }
}
#endif
