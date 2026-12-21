using System;
using System.Buffers;

namespace Stringlets;

// Searching and comparing the builder's text, and replacing ignoring case (spec: stringlet-builder, "Searching a
// builder"). Additions beyond StringBuilder: ordinal by default, Ordinal and OrdinalIgnoreCase only, results as the
// same string member gives on .NET 11 for the builder's text. The text is never made into a string: a range inside one
// segment is searched in place, and a range across segments is copied into a pooled buffer first.
public sealed partial class StringletBuilder
{
    #region Contains / IndexOf / LastIndexOf

    /// <summary>Returns whether the text contains <paramref name="value"/>.</summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("Hello, ").Append("World");
    /// Console.WriteLine(builder.Contains("world")); // False
    /// Console.WriteLine(builder.Contains("world", StringComparison.OrdinalIgnoreCase)); // True
    /// </code>
    /// </example>
    public bool Contains(char value) => IndexOf(value) >= 0;

    /// <summary>Returns whether the text contains <paramref name="value"/> (ordinal).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    public bool Contains(Stringlet value) => IndexOf(value, 0, StringComparison.Ordinal) >= 0;

    /// <summary>Returns whether the text contains <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool Contains(Stringlet value, StringComparison comparisonType) => IndexOf(value, 0, comparisonType) >= 0;

    /// <summary>Returns the index of the first <paramref name="value"/> in the text, or -1.</summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("Hello, ").Append("World");
    /// Console.WriteLine(builder.IndexOf("o, W")); // 4
    /// Console.WriteLine(builder.IndexOf("WORLD", StringComparison.OrdinalIgnoreCase)); // 7
    /// </code>
    /// </example>
    public int IndexOf(char value) => IndexOf(value, 0);

    /// <summary>Returns the index of the first <paramref name="value"/> at or after <paramref name="startIndex"/>, or -1.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public int IndexOf(char value, int startIndex)
    {
        char[]? rented = null;
        try
        {
            return TextSearch.IndexOf(Text(ref rented), value, startIndex);
        }
        finally
        {
            Return(rented);
        }
    }

    /// <summary>
    /// Returns the index of the first <paramref name="value"/> in the text, or -1. Ordinal, unlike
    /// <c>string.IndexOf(string)</c>, which is culture-sensitive.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    public int IndexOf(Stringlet value) => IndexOf(value, 0, StringComparison.Ordinal);

    /// <summary>Returns the index of the first <paramref name="value"/> at or after <paramref name="startIndex"/> (ordinal), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public int IndexOf(Stringlet value, int startIndex) => IndexOf(value, startIndex, StringComparison.Ordinal);

    /// <summary>Returns the index of the first <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public int IndexOf(Stringlet value, StringComparison comparisonType) => IndexOf(value, 0, comparisonType);

    /// <summary>
    /// Returns the index of the first <paramref name="value"/> at or after <paramref name="startIndex"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public int IndexOf(Stringlet value, int startIndex, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        char[]? rented = null;
        try
        {
            return TextSearch.IndexOf(Text(ref rented), value.AsSpan(), startIndex, comparisonType);
        }
        finally
        {
            Return(rented);
        }
    }

    /// <summary>Returns the index of the last <paramref name="value"/> in the text, or -1.</summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("Hello, ").Append("World");
    /// Console.WriteLine(builder.LastIndexOf('o')); // 8
    /// </code>
    /// </example>
    public int LastIndexOf(char value) => _length == 0 ? -1 : LastIndexOf(value, _length - 1);

    /// <summary>Returns the index of the last <paramref name="value"/> at or before <paramref name="startIndex"/>, or -1.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public int LastIndexOf(char value, int startIndex)
    {
        char[]? rented = null;
        try
        {
            return TextSearch.LastIndexOf(Text(ref rented), value, startIndex);
        }
        finally
        {
            Return(rented);
        }
    }

    /// <summary>Returns the index of the last <paramref name="value"/> in the text (ordinal), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    public int LastIndexOf(Stringlet value) => LastIndexOf(value, _length - 1, StringComparison.Ordinal);

    /// <summary>Returns the index of the last <paramref name="value"/> at or before <paramref name="startIndex"/> (ordinal), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public int LastIndexOf(Stringlet value, int startIndex) => LastIndexOf(value, startIndex, StringComparison.Ordinal);

    /// <summary>Returns the index of the last <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public int LastIndexOf(Stringlet value, StringComparison comparisonType) => LastIndexOf(value, _length - 1, comparisonType);

    /// <summary>
    /// Returns the index of the last <paramref name="value"/> lying entirely at or before <paramref name="startIndex"/>,
    /// compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public int LastIndexOf(Stringlet value, int startIndex, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        char[]? rented = null;
        try
        {
            return TextSearch.LastIndexOf(Text(ref rented), value.AsSpan(), startIndex, comparisonType);
        }
        finally
        {
            Return(rented);
        }
    }

    #endregion

    #region StartsWith / EndsWith / Equals

    /// <summary>
    /// Returns whether the text starts with <paramref name="value"/>. Ordinal, unlike <c>string.StartsWith(string)</c>,
    /// which is culture-sensitive.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("Content-Type: ").Append("text/plain");
    /// Console.WriteLine(builder.StartsWith("content-type", StringComparison.OrdinalIgnoreCase)); // True
    /// </code>
    /// </example>
    public bool StartsWith(Stringlet value) => StartsWith(value, StringComparison.Ordinal);

    /// <summary>Returns whether the text starts with <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool StartsWith(Stringlet value, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        return value.Length <= _length && RangeEquals(0, value, comparisonType);
    }

    /// <summary>
    /// Returns whether the text ends with <paramref name="value"/>. Ordinal, unlike <c>string.EndsWith(string)</c>, which
    /// is culture-sensitive.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("report").Append(".TXT");
    /// Console.WriteLine(builder.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)); // True
    /// </code>
    /// </example>
    public bool EndsWith(Stringlet value) => EndsWith(value, StringComparison.Ordinal);

    /// <summary>Returns whether the text ends with <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool EndsWith(Stringlet value, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        return value.Length <= _length && RangeEquals(_length - value.Length, value, comparisonType);
    }

    /// <summary>
    /// Returns whether the text equals <paramref name="value"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase). A null-state <paramref name="value"/> is equal to no text.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool Equals(Stringlet value, StringComparison comparisonType)
    {
        Stringlet.CheckOrdinalComparison(comparisonType);
        return !value.IsNull && value.Length == _length && RangeEquals(0, value, comparisonType);
    }

    private bool RangeEquals(int start, Stringlet value, StringComparison comparison)
    {
        char[]? rented = null;
        try
        {
            return TextSearch.Equal(Text(start, value.Length, ref rented), value.AsSpan(), comparison);
        }
        finally
        {
            Return(rented);
        }
    }

    #endregion

    #region Replace ignoring case

    /// <summary>
    /// Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), referencing a long replacement instead of
    /// copying it. An empty <paramref name="newValue"/> removes the matches.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="oldValue"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="oldValue"/> is empty, or <paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public StringletBuilder Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType) =>
        Replace(oldValue, newValue, 0, _length, comparisonType);

    /// <summary>
    /// Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="oldValue"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="oldValue"/> is empty, or <paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is outside the text.</exception>
    public StringletBuilder Replace(Stringlet oldValue, Stringlet newValue, int startIndex, int count, StringComparison comparisonType)
    {
        if (oldValue.IsNull) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        Stringlet.CheckOrdinalComparison(comparisonType);
        return ReplaceCore(oldValue.AsSpan(), newValue.OriginalString ?? string.Empty, newValue.Start, newValue.Length, startIndex, count, comparisonType);
    }

    #endregion

    private static void CheckSearch(Stringlet value, StringComparison comparisonType)
    {
        if (value.IsNull) ThrowHelper.ThrowArgumentNull(nameof(value));
        Stringlet.CheckOrdinalComparison(comparisonType);
    }

    private ReadOnlySpan<char> Text(ref char[]? rented) => Text(0, _length, ref rented);

    /// <summary>
    /// The text of <c>[start, start + count)</c>: the segment's own text when the range lies in one segment, otherwise a
    /// copy in a pooled buffer, which the caller returns with <see cref="Return"/>.
    /// </summary>
    private ReadOnlySpan<char> Text(int start, int count, ref char[]? rented)
    {
        if (count == 0) return default;
        int i = FindSegment(start, out int segmentStart);
        ref BuilderSegment segment = ref _segments[i];
        if (start + count <= segmentStart + segment.Length) return segment.Span.Slice(start - segmentStart, count);
        rented = ArrayPool<char>.Shared.Rent(count);
        Span<char> buffer = rented.AsSpan(0, count);
        CopyRange(start, buffer);
        return buffer;
    }

    private static void Return(char[]? rented)
    {
        if (rented is not null) ArrayPool<char>.Shared.Return(rented);
    }
}
