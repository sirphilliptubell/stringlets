using System;
using System.Collections;
using System.Collections.Generic;

namespace Stringlets;

public readonly partial struct Stringlet
{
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
    public BetweenEnumerable EnumerateBetween(Stringlet left, Stringlet right)
    {
        CheckEnumerateDelimiters(left, right, StringComparison.Ordinal);
        return new BetweenEnumerable(this, left, right, StringComparison.Ordinal, Keep.None);
    }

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

    private static void CheckEnumerateDelimiters(in Stringlet left, in Stringlet right, StringComparison comparisonType)
    {
        CheckDelimiters(left, right, comparisonType);
        // An empty delimiter would match at every position.
        if (left._length == 0) ThrowHelper.ThrowArgument("The delimiter cannot be empty.", nameof(left));
        if (right._length == 0) ThrowHelper.ThrowArgument("The delimiter cannot be empty.", nameof(right));
    }
}

/// <summary>Every text between two delimiters in a <see cref="Stringlet"/>, as views over the same source string.</summary>
public readonly partial struct BetweenEnumerable : IEnumerable<Stringlet>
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

#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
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
#endif

    /// <summary>Returns the enumerator.</summary>
    public BetweenEnumerator GetEnumerator() => new(_source, _left, _right, _leftChar, _rightChar, _comparison, _chars, _keep);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the texts between two delimiters in a <see cref="Stringlet"/>.</summary>
public partial struct BetweenEnumerator : IEnumerator<Stringlet>
{
    private readonly Stringlet _source;
    private readonly Stringlet _left, _right;
    private readonly char _leftChar, _rightChar;
    private readonly StringComparison _comparison;
    private readonly bool _chars;
    private readonly Keep _keep;
    private int _position;
    private Stringlet _current;

#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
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
#endif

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
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        int next;
        // The text before was long: the next delimiters are likely far as well.
        bool found = !_chars
            ? _source.TryBetweenFrom(_position, _left, _right, _comparison, _keep, out _current, out next)
            : DictionaryHashing.RuntimeHashes || _current.Length > Stringlet.PinnedBetween
                ? _source.TryBetweenFrom(_position, _leftChar, _rightChar, _keep, out _current, out next)
                : _source.TryBetweenPinned(_position, _leftChar, _rightChar, _keep, out _current, out next);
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
