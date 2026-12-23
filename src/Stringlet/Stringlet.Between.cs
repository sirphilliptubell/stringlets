using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Text between two delimiters (spec: delimiter-search). Additions beyond System.String, ordinal by default, accepting
// only Ordinal and OrdinalIgnoreCase, like the split-once helpers they are built on: a match is TrySplitFirst(left)
// followed by TrySplitFirst(right) on the rest, so empty delimiters, the null state and comparisons behave as there.
public readonly partial struct Stringlet
{
    #region Between / TryBetween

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
    public bool TryBetween(char left, char right, out Stringlet result) => TryBetweenFrom(0, left, right, Keep.None, out result, out _);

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

    /// <inheritdoc cref="TryBetweenFrom(int, char, char, Keep, out Stringlet, out int)"/>
#if NET10_0_OR_GREATER
    internal bool TryBetweenFrom(int start, in Stringlet left, in Stringlet right, StringComparison comparisonType, Keep keep, out Stringlet result, out int next)
    {
        if (FindBetween(start, left, right, comparisonType, keep, out int first, out int length, out next))
        {
            result = SliceUnchecked(first, length);
            return true;
        }
        result = SliceUnchecked(_length, 0);
        return false;
    }

    /// <summary>
    /// The positions <see cref="TryBetweenFrom(int, in Stringlet, in Stringlet, StringComparison, Keep, out Stringlet, out int)"/>
    /// finds, without building the view, so <see cref="BetweenEnumerator"/> writes its current view once. The delimiters
    /// come by reference rather than as copies. (On .NET 8 this made ignoring case slower at 32 and 256 characters, so
    /// there the method below stays as it was.)
    /// </summary>
    internal bool FindBetween(int start, in Stringlet left, in Stringlet right, StringComparison comparisonType, Keep keep, out int first, out int length, out int next)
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
                first = (keep & Keep.Left) != 0 ? from - left._length : from;
                length = ((keep & Keep.Right) != 0 ? next : innerEnd) - first;
                return true;
            }
        }
        first = length = 0;
        next = _length;
        return false;
    }
#else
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
    private const int ShortDelimiterSearch = 16;   // at 15: 9.0 against 9.7 ns; at 16: 10.8 against 9.8 ns
#endif

    /// <summary>The index of a non-empty delimiter in this view, or -1 (Ordinal or OrdinalIgnoreCase).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int FindDelimiter(ReadOnlySpan<char> value, StringComparison comparisonType)
    {
        ReadOnlySpan<char> text = AsSpan();
        if (comparisonType != StringComparison.Ordinal) return text.IndexOf(value, comparisonType);
        return text.Length < ShortDelimiterSearch ? ShortIndexOf(text, value) : text.IndexOf(value);
    }
#endif

#if NET8_0_OR_GREATER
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

    private static void CheckEnumerateDelimiters(Stringlet left, Stringlet right, StringComparison comparisonType)
    {
        CheckDelimiters(left, right, comparisonType);
        // An empty delimiter would match at every position.
        if (left._length == 0) ThrowHelper.ThrowArgument("The delimiter cannot be empty.", nameof(left));
        if (right._length == 0) ThrowHelper.ThrowArgument("The delimiter cannot be empty.", nameof(right));
    }

    private static void CheckKeep(Keep keep)
    {
        if ((uint)keep > (uint)Keep.Both) ThrowHelper.ThrowArgumentOutOfRange(nameof(keep));
    }

    private static void CheckDelimiters(Stringlet left, Stringlet right, StringComparison comparisonType)
    {
        if (left._value is null) ThrowHelper.ThrowArgumentNull(nameof(left));
        if (right._value is null) ThrowHelper.ThrowArgumentNull(nameof(right));
        CheckOrdinalComparison(comparisonType);
    }

    #endregion

    #region EnumerateBetween

    /// <summary>
    /// Returns every text between <paramref name="left"/> and <paramref name="right"/>, left to right: after each match
    /// the search resumes where its <paramref name="right"/> ends, and a <paramref name="left"/> with no
    /// <paramref name="right"/> after it ends the sequence. <c>foreach</c> doesn't allocate.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet template = "Dear {title} {name},";
    /// Console.WriteLine(string.Join(",", template.EnumerateBetween('{', '}'))); // title,name
    /// </code>
    /// </example>
    public BetweenEnumerable EnumerateBetween(char left, char right) => new(this, left, right, Keep.None);

    /// <summary>
    /// Returns every text between <paramref name="left"/> and <paramref name="right"/> (ordinal), left to right. See
    /// <see cref="EnumerateBetween(char, char)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty.</exception>
    public BetweenEnumerable EnumerateBetween(Stringlet left, Stringlet right) => EnumerateBetween(left, right, StringComparison.Ordinal);

    /// <summary>
    /// Returns every text between <paramref name="left"/> and <paramref name="right"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase). See <see cref="EnumerateBetween(char, char)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty, or <paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public BetweenEnumerable EnumerateBetween(Stringlet left, Stringlet right, StringComparison comparisonType)
    {
        CheckEnumerateDelimiters(left, right, comparisonType);
        return new BetweenEnumerable(this, left, right, comparisonType, Keep.None);
    }

    /// <summary>
    /// Returns every text between <paramref name="left"/> and <paramref name="right"/>, as
    /// <see cref="EnumerateBetween(char, char)"/> does, each widened to include the delimiters <paramref name="keep"/>
    /// names. The search resumes after each right delimiter whatever <paramref name="keep"/> says.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine(string.Join(",", "{a} {b}".AsStringlet().EnumerateBetween('{', '}', Keep.Both))); // {a},{b}
    /// </code>
    /// </example>
    public BetweenEnumerable EnumerateBetween(char left, char right, Keep keep)
    {
        CheckKeep(keep);
        return new BetweenEnumerable(this, left, right, keep);
    }

    /// <summary>
    /// Returns every text between <paramref name="left"/> and <paramref name="right"/> (ordinal), each widened to
    /// include the delimiters <paramref name="keep"/> names.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    public BetweenEnumerable EnumerateBetween(Stringlet left, Stringlet right, Keep keep) =>
        EnumerateBetween(left, right, StringComparison.Ordinal, keep);

    /// <summary>
    /// Returns every text between <paramref name="left"/> and <paramref name="right"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), each widened to include the delimiters
    /// <paramref name="keep"/> names.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="left"/> or <paramref name="right"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="left"/> or <paramref name="right"/> is empty, or <paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is not a combination of <see cref="Keep.Left"/> and <see cref="Keep.Right"/>.</exception>
    public BetweenEnumerable EnumerateBetween(Stringlet left, Stringlet right, StringComparison comparisonType, Keep keep)
    {
        CheckEnumerateDelimiters(left, right, comparisonType);
        CheckKeep(keep);
        return new BetweenEnumerable(this, left, right, comparisonType, keep);
    }

    #endregion
}

/// <summary>Every text between two delimiters in a <see cref="Stringlet"/>, as views over the same source string.</summary>
public readonly struct BetweenEnumerable : IEnumerable<Stringlet>
{
    private readonly Stringlet _source;
    private readonly Stringlet _left, _right;
    private readonly char _leftChar, _rightChar;
    private readonly StringComparison _comparison;
    private readonly bool _chars;
    private readonly Keep _keep;

    internal BetweenEnumerable(Stringlet source, char left, char right, Keep keep)
    {
        _keep = keep;
        _source = source;
        _left = _right = default;
        _leftChar = left;
        _rightChar = right;
        _comparison = StringComparison.Ordinal;
        _chars = true;
    }

    internal BetweenEnumerable(Stringlet source, Stringlet left, Stringlet right, StringComparison comparison, Keep keep)
    {
        _keep = keep;
        _source = source;
        _left = left;
        _right = right;
        _leftChar = _rightChar = default;
        _comparison = comparison;
        _chars = false;
    }

    /// <summary>Returns the enumerator.</summary>
    public BetweenEnumerator GetEnumerator() => new(_source, _left, _right, _leftChar, _rightChar, _comparison, _chars, _keep);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the texts between two delimiters in a <see cref="Stringlet"/>.</summary>
public struct BetweenEnumerator : IEnumerator<Stringlet>
{
    private readonly Stringlet _source;
    private readonly Stringlet _left, _right;
    private readonly char _leftChar, _rightChar;
    private readonly StringComparison _comparison;
    private readonly bool _chars;
    private readonly Keep _keep;
    private int _position;
    private Stringlet _current;

    internal BetweenEnumerator(Stringlet source, Stringlet left, Stringlet right, char leftChar, char rightChar, StringComparison comparison, bool chars, Keep keep)
    {
        _keep = keep;
        _source = source;
        _left = left;
        _right = right;
        _leftChar = leftChar;
        _rightChar = rightChar;
        _comparison = comparison;
        _chars = chars;
        _position = 0;
        _current = default;
    }

    /// <summary>Gets the current text.</summary>
    public readonly Stringlet Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Advances to the next text between the delimiters.</summary>
    public bool MoveNext()
    {
        if (_position >= _source.Length)
        {
            _current = default;
            return false;
        }
#if NET10_0_OR_GREATER
        if (!_chars)
        {
            // String delimiters: positions first, then the view written once (no write of a result that is then cleared).
            if (_source.FindBetween(_position, _left, _right, _comparison, _keep, out int first, out int length, out int after))
            {
                _position = after;
                _current = _source.SliceUnchecked(first, length);
                return true;
            }
            _position = _source.Length;
            _current = default;
            return false;
        }
        bool found = _source.TryBetweenFrom(_position, _leftChar, _rightChar, _keep, out _current, out int next);
#else
        bool found = _chars
            ? _source.TryBetweenFrom(_position, _leftChar, _rightChar, _keep, out _current, out int next)
            : _source.TryBetweenFrom(_position, _left, _right, _comparison, _keep, out _current, out next);
#endif
        _position = next;
        if (!found)
        {
            _position = _source.Length;
            _current = default;
        }
        return found;
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <summary>Does nothing.</summary>
    public readonly void Dispose()
    {
    }
}
