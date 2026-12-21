using System;
using System.Collections;
using System.Collections.Generic;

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
    public bool TryBetween(char left, char right, out Stringlet result) => TryBetweenFrom(0, left, right, out result, out _);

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
        return TryBetweenFrom(0, left, right, comparisonType, out result, out _);
    }

    /// <summary>The match starting the search at <paramref name="start"/>; <paramref name="next"/> is where the match's <c>right</c> ends.</summary>
    internal bool TryBetweenFrom(int start, char left, char right, out Stringlet result, out int next)
    {
        ReadOnlySpan<char> text = AsSpan();
        int l = text.Slice(start).IndexOf(left);
        if (l >= 0)
        {
            int from = start + l + 1;
            int r = text.Slice(from).IndexOf(right);
            if (r >= 0)
            {
                result = SliceUnchecked(from, r);
                next = from + r + 1;
                return true;
            }
        }
        result = SliceUnchecked(_length, 0);
        next = _length;
        return false;
    }

    /// <inheritdoc cref="TryBetweenFrom(int, char, char, out Stringlet, out int)"/>
    internal bool TryBetweenFrom(int start, Stringlet left, Stringlet right, StringComparison comparisonType, out Stringlet result, out int next)
    {
        if (SliceUnchecked(start).TrySplitFirst(left, comparisonType, out _, out Stringlet rest) &&
            rest.TrySplitFirst(right, comparisonType, out Stringlet inner, out Stringlet after))
        {
            result = inner;
            next = after._start - _start;
            return true;
        }
        result = SliceUnchecked(_length, 0);
        next = _length;
        return false;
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
    public BetweenEnumerable EnumerateBetween(char left, char right) => new(this, left, right);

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
        CheckDelimiters(left, right, comparisonType);
        // An empty delimiter would match at every position.
        if (left._length == 0) ThrowHelper.ThrowArgument("The delimiter cannot be empty.", nameof(left));
        if (right._length == 0) ThrowHelper.ThrowArgument("The delimiter cannot be empty.", nameof(right));
        return new BetweenEnumerable(this, left, right, comparisonType);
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

    internal BetweenEnumerable(Stringlet source, char left, char right)
    {
        _source = source;
        _left = _right = default;
        _leftChar = left;
        _rightChar = right;
        _comparison = StringComparison.Ordinal;
        _chars = true;
    }

    internal BetweenEnumerable(Stringlet source, Stringlet left, Stringlet right, StringComparison comparison)
    {
        _source = source;
        _left = left;
        _right = right;
        _leftChar = _rightChar = default;
        _comparison = comparison;
        _chars = false;
    }

    /// <summary>Returns the enumerator.</summary>
    public BetweenEnumerator GetEnumerator() => new(_source, _left, _right, _leftChar, _rightChar, _comparison, _chars);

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
    private int _position;
    private Stringlet _current;

    internal BetweenEnumerator(Stringlet source, Stringlet left, Stringlet right, char leftChar, char rightChar, StringComparison comparison, bool chars)
    {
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
        bool found = _chars
            ? _source.TryBetweenFrom(_position, _leftChar, _rightChar, out _current, out int next)
            : _source.TryBetweenFrom(_position, _left, _right, _comparison, out _current, out next);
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
