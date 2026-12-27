using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Text between two delimiters (spec: delimiter-search). Additions beyond System.String, ordinal by default, accepting
// only Ordinal and OrdinalIgnoreCase, like the split-once helpers they are built on: a match is TrySplitFirst(left)
// followed by TrySplitFirst(right) on the rest, so empty delimiters, the null state and comparisons behave as there.
public readonly partial struct Stringlet
{
    /// <summary>
    /// Returns the text after the first <paramref name="left"/> and before the first <paramref name="right"/> after it,
    /// or the empty view at the end of this view when either is missing. Nested delimiters are not balanced:
    /// <c>"[a[b]c]".Between('[', ']')</c> is <c>"a[b"</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("max(a, b)".AsStringlet().Between('(', ')')); // a, b
    /// Console.WriteLine("max".AsStringlet().Between('(', ')').Length); // 0
    /// </code>
    /// </example>
    public Stringlet Between(char left, char right)
    {
        TryBetween(left, right, out Stringlet result);
        return result;
    }

    /// <summary>
    /// Returns the text after the first <paramref name="left"/> and before the first <paramref name="right"/> after it
    /// (ordinal), or the empty view at the end of this view when either is missing. An empty <paramref name="left"/>
    /// matches at the start, and an empty <paramref name="right"/> right after <paramref name="left"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    public Stringlet Between(Stringlet left, Stringlet right) => Between(left, right, StringComparison.Ordinal);

    /// <summary>
    /// Returns the text between <paramref name="left"/> and <paramref name="right"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase). See <see cref="Between(Stringlet, Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet Between(Stringlet left, Stringlet right, StringComparison comparisonType)
    {
        TryBetween(left, right, comparisonType, out Stringlet result);
        return result;
    }

    /// <summary>
    /// Finds the text after the first <paramref name="left"/> and before the first <paramref name="right"/> after it.
    /// Returns <see langword="false"/> when either is missing; <paramref name="result"/> is always what
    /// <see cref="Between(char, char)"/> returns: the empty view at the end of this view when not found.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet html = "&lt;b&gt;bold&lt;/b&gt;";
    /// Console.WriteLine(html.TryBetween("&lt;b&gt;", "&lt;/b&gt;", out Stringlet inner)); // True
    /// Console.WriteLine(inner); // bold
    /// </code>
    /// </example>
    public bool TryBetween(char left, char right, out Stringlet result)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (_length is > 0 and < PinnedBetween && !DictionaryHashing.RuntimeHashes) return TryBetweenPinned(0, left, right, Keep.None, out result, out _);
#endif
        return TryBetweenFrom(0, left, right, Keep.None, out result, out _);
    }

    /// <summary>
    /// Finds the text between <paramref name="left"/> and <paramref name="right"/> (ordinal). Returns
    /// <see langword="false"/> when either is missing; <paramref name="result"/> is always what
    /// <see cref="Between(Stringlet, Stringlet)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    public bool TryBetween(Stringlet left, Stringlet right, out Stringlet result) =>
        TryBetween(left, right, StringComparison.Ordinal, out result);

    /// <summary>
    /// Finds the text between <paramref name="left"/> and <paramref name="right"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase). See
    /// <see cref="TryBetween(Stringlet, Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryBetween(Stringlet left, Stringlet right, StringComparison comparisonType, out Stringlet result)
    {
        CheckDelimiters(left, right, comparisonType);
        return TryBetweenFrom(0, left, right, comparisonType, Keep.None, out result, out _);
    }

    /// <summary>
    /// Returns the text between the first <paramref name="left"/> and the first <paramref name="right"/> after it, as
    /// <see cref="Between(char, char)"/> does, widened to include the delimiters <paramref name="keep"/> names. When
    /// either is missing, returns the empty view at the end of this view.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("za bz".AsStringlet().Between('a', 'b', Keep.Left)); // "a "
    /// Console.WriteLine("f(x)".AsStringlet().Between('(', ')', Keep.Both)); // (x)
    /// </code>
    /// </example>
    public Stringlet Between(char left, char right, Keep keep)
    {
        TryBetween(left, right, keep, out Stringlet result);
        return result;
    }

    /// <summary>
    /// Returns the text between <paramref name="left"/> and <paramref name="right"/> (ordinal), as
    /// <see cref="Between(Stringlet, Stringlet)"/> does, widened to include the delimiters <paramref name="keep"/> names.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    public Stringlet Between(Stringlet left, Stringlet right, Keep keep) => Between(left, right, StringComparison.Ordinal, keep);

    /// <summary>
    /// Returns the text between <paramref name="left"/> and <paramref name="right"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), widened to include the delimiters
    /// <paramref name="keep"/> names. A kept delimiter is this view's text, in its own casing.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    public Stringlet Between(Stringlet left, Stringlet right, StringComparison comparisonType, Keep keep)
    {
        TryBetween(left, right, comparisonType, keep, out Stringlet result);
        return result;
    }

    /// <summary>
    /// Finds the text between the first <paramref name="left"/> and the first <paramref name="right"/> after it,
    /// widened to include the delimiters <paramref name="keep"/> names. Returns <see langword="false"/> when either is
    /// missing; <paramref name="result"/> is then the empty view at the end of this view.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("f(x)".AsStringlet().TryBetween('(', ')', Keep.Both, out Stringlet group)); // True
    /// Console.WriteLine(group); // (x)
    /// </code>
    /// </example>
    public bool TryBetween(char left, char right, Keep keep, out Stringlet result)
    {
        CheckKeep(keep);
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (_length is > 0 and < PinnedBetween && !DictionaryHashing.RuntimeHashes) return TryBetweenPinned(0, left, right, keep, out result, out _);
#endif
        return TryBetweenFrom(0, left, right, keep, out result, out _);
    }

    /// <summary>
    /// Finds the text between <paramref name="left"/> and <paramref name="right"/> (ordinal), widened to include the
    /// delimiters <paramref name="keep"/> names. Returns <see langword="false"/> when either is missing.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    public bool TryBetween(Stringlet left, Stringlet right, Keep keep, out Stringlet result) =>
        TryBetween(left, right, StringComparison.Ordinal, keep, out result);

    /// <summary>
    /// Finds the text between <paramref name="left"/> and <paramref name="right"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), widened to include the delimiters
    /// <paramref name="keep"/> names. Returns <see langword="false"/> when either is missing.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    public bool TryBetween(Stringlet left, Stringlet right, StringComparison comparisonType, Keep keep, out Stringlet result)
    {
        CheckDelimiters(left, right, comparisonType);
        CheckKeep(keep);
        return TryBetweenFrom(0, left, right, comparisonType, keep, out result, out _);
    }

    /// <summary>The match starting the search at <paramref name="start"/>, widened by <paramref name="keep"/>; <paramref name="next"/> is where the match's <c>right</c> ends.</summary>
    internal bool TryBetweenFrom(int start, char left, char right, Keep keep, out Stringlet result, out int next)
    {
        ReadOnlySpan<char> text = AsSpan();
        int l = text.Slice(start).IndexOf(left);
        if (l >= 0)
        {
            int from = start + l + 1;
            int r = text.Slice(from).IndexOf(right);
            if (r >= 0)
            {
                next = from + r + 1;
                // A char delimiter is one character: widen by one on each kept side.
                int first = (keep & Keep.Left) != 0 ? from - 1 : from;
                int end = (keep & Keep.Right) != 0 ? next : from + r;
                result = SliceUnchecked(first, end - first);
                return true;
            }
        }
        result = SliceUnchecked(_length, 0);
        next = _length;
        return false;
    }

#if !NET10_0_OR_GREATER && !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    /// <inheritdoc cref="TryBetweenFrom(int, char, char, Keep, out Stringlet, out int)"/>
    internal bool TryBetweenFrom(int start, Stringlet left, Stringlet right, StringComparison comparisonType, Keep keep, out Stringlet result, out int next)
    {
        // Under Ordinal and OrdinalIgnoreCase a match is as long as the delimiter, so two searches give the positions
        // directly, without the intermediate views of two splits (change perf-parity-round-1). A kept delimiter is the
        // source's text.
        int l = left._length == 0 ? 0 : SliceUnchecked(start).FindDelimiter(DelimiterOf(left), comparisonType);
        if (l >= 0)
        {
            int from = start + l + left._length;
            int r = right._length == 0 ? 0 : SliceUnchecked(from).FindDelimiter(DelimiterOf(right), comparisonType);
            if (r >= 0)
            {
                int innerEnd = from + r;
                next = innerEnd + right._length;
                int first = (keep & Keep.Left) != 0 ? from - left._length : from;
                int end = (keep & Keep.Right) != 0 ? next : innerEnd;
                result = SliceUnchecked(first, end - first);
                return true;
            }
        }
        result = SliceUnchecked(_length, 0);
        next = _length;
        return false;
    }
#endif

#if NET8_0_OR_GREATER
    // Below this many characters, a plain loop finds an ordinal delimiter faster than IndexOf's setup. Swept one length
    // at a time, a two-character delimiter that isn't there (x64, AVX2).
#if NET10_0_OR_GREATER
    private const int ShortDelimiterSearch = 12;   // at 11: 7.8 against 8.4 ns; at 12: 9.7 against 8.4 ns
#else
    private const int ShortIgnoreCaseSearch = 20;
    private const int ShortDelimiterSearch = 16;   // at 15: 9.0 against 9.7 ns; at 16: 10.8 against 9.8 ns
#endif

    /// <summary>The index of a non-empty delimiter in this view, or -1 (Ordinal or OrdinalIgnoreCase).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int FindDelimiter(ReadOnlySpan<char> value, StringComparison comparisonType)
    {
        ReadOnlySpan<char> text = AsSpan();
        if (comparisonType != StringComparison.Ordinal)
        {
#if NET10_0_OR_GREATER
            return TextSearch.IndexOfIgnoreCase(text, value);
#else
            return text.Length < ShortIgnoreCaseSearch ? TextSearch.ShortIndexOfIgnoreCase(text, value) : text.IndexOf(value, StringComparison.OrdinalIgnoreCase);
#endif
        }
        return text.Length < ShortDelimiterSearch ? ShortIndexOf(text, value) : text.IndexOf(value);
    }

    private static ReadOnlySpan<char> DelimiterOf(in Stringlet delimiter) => delimiter.AsSpan();
#else
    private static Stringlet DelimiterOf(Stringlet delimiter) => delimiter;

    private int FindDelimiter(Stringlet value, StringComparison comparisonType) => FindOrdinal(value, comparisonType, last: false);
#endif

    /// <summary>The first index of <paramref name="value"/> (non-empty) in <paramref name="text"/>, or -1: a plain loop, for short text.</summary>
    internal static int ShortIndexOf(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        char first = value[0];
        for (int i = 0; i <= text.Length - value.Length; i++)
        {
            if (text[i] != first) continue;
            int k = 1;
            while (k < value.Length && text[i + k] == value[k]) k++;
            if (k == value.Length) return i;
        }
        return -1;
    }

    private static void CheckKeep(Keep keep)
    {
        if ((uint)keep > (uint)Keep.Both) ThrowHelper.ThrowArgumentOutOfRange(nameof(keep));
    }

    private static void CheckDelimiters(in Stringlet left, in Stringlet right, StringComparison comparisonType)
    {
        if (left._value is null) ThrowHelper.ThrowArgumentNull(nameof(left));
        if (right._value is null) ThrowHelper.ThrowArgumentNull(nameof(right));
        CheckOrdinalComparison(comparisonType);
    }
}
