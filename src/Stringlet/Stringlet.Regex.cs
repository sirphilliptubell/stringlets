using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stringlets;

// Regex matching and splitting. The view is the whole input: anchors and lookarounds see nothing outside it.
public readonly partial struct Stringlet
{
    /// <summary>
    /// Returns the matches of <paramref name="regex"/> in this view, in the order <see cref="Regex.Matches(string)"/>
    /// gives them, each as a view over the same source string. On net8.0 and later, enumerating allocates nothing per
    /// match; on earlier targets each match allocates a <see cref="Match"/>, but the text is never copied.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    /// <example>
    /// <code>
    /// Stringlet text = "a1 b22 c333";
    /// Console.WriteLine(string.Join(",", text.EnumerateMatches(new Regex(@"\d+")))); // 1,22,333
    /// </code>
    /// </example>
    public RegexMatchEnumerable EnumerateMatches(Regex regex)
    {
        if (regex is null) ThrowHelper.ThrowArgumentNull(nameof(regex));
        return new RegexMatchEnumerable(regex, this);
    }

    /// <summary>
    /// Returns the text between the matches of <paramref name="regex"/>, the same pieces as .NET 9's
    /// <c>Regex.EnumerateSplits</c>. Unlike <see cref="Regex.Split(string)"/>, captured groups are not inserted.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    public RegexSplitEnumerable EnumerateSplit(Regex regex) => EnumerateSplit(regex, 0);

    /// <summary>
    /// Returns at most <paramref name="count"/> pieces of text between the matches of <paramref name="regex"/> (0 means
    /// no limit); the last piece holds the rest of the view.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public RegexSplitEnumerable EnumerateSplit(Regex regex, int count)
    {
        if (regex is null) ThrowHelper.ThrowArgumentNull(nameof(regex));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        return new RegexSplitEnumerable(regex, this, count);
    }

    /// <summary>Splits this view at the matches of <paramref name="regex"/>; see <see cref="EnumerateSplit(Regex)"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    public Stringlet[] Split(Regex regex) => EnumerateSplit(regex, 0).ToArray();

    /// <summary>Splits this view into at most <paramref name="count"/> pieces; see <see cref="EnumerateSplit(Regex, int)"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public Stringlet[] Split(Regex regex, int count) => EnumerateSplit(regex, count).ToArray();
}

/// <summary>The matches of a regex in a <see cref="Stringlet"/>, as views over the same source string.</summary>
public readonly struct RegexMatchEnumerable : IEnumerable<Stringlet>
{
    private readonly Regex _regex;
    private readonly Stringlet _source;

    internal RegexMatchEnumerable(Regex regex, Stringlet source)
    {
        _regex = regex;
        _source = source;
    }

    /// <summary>Returns the enumerator.</summary>
    public RegexMatchEnumerator GetEnumerator() => new(_regex, _source);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the matches of a regex in a <see cref="Stringlet"/>.</summary>
public struct RegexMatchEnumerator : IEnumerator<Stringlet>
{
    private readonly Regex _regex;
    private readonly Stringlet _source;   // never null-state: a null-state view is searched as empty
    private Stringlet _current;
    private bool _done;
#if NET7_0_OR_GREATER
    private int _startAt;
    private bool _previousEmpty;
#else
    private Match? _match;
#endif

    internal RegexMatchEnumerator(Regex regex, Stringlet source)
    {
        _regex = regex;
        _source = source.IsNull ? Stringlet.Empty : source;
        _current = default;
        _done = false;
#if NET7_0_OR_GREATER
        _startAt = regex.RightToLeft ? _source.Length : 0;
        _previousEmpty = false;
#else
        _match = null;
#endif
    }

    /// <summary>Gets the current match.</summary>
    public readonly Stringlet Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Advances to the next match.</summary>
    public bool MoveNext()
    {
        if (_done) return false;
#if NET7_0_OR_GREATER
        // Each step restarts the span search where the last match ended, as the runtime's own enumerator does per
        // match. After an empty match it moves on one char first, as the runtime does, so it cannot match there again.
        ReadOnlySpan<char> input = _source.AsSpan();
        bool rightToLeft = _regex.RightToLeft;
        int startAt = _startAt;
        if (_previousEmpty)
        {
            if (rightToLeft ? startAt == 0 : startAt == input.Length) return Finish();
            startAt += rightToLeft ? -1 : 1;
        }
        foreach (ValueMatch match in _regex.EnumerateMatches(input, startAt))
        {
            _current = _source.SliceUnchecked(match.Index, match.Length);
            _startAt = rightToLeft ? match.Index : match.Index + match.Length;
            _previousEmpty = match.Length == 0;
            return true;
        }
        return Finish();
#else
        // Match(input, beginning, length) treats that range as the whole input; NextMatch keeps the range.
        Match match = _match is null ? _regex.Match(_source.OriginalString!, _source.Start, _source.Length) : _match.NextMatch();
        if (!match.Success) return Finish();
        _match = match;
        _current = new Stringlet(_source.OriginalString!, match.Index, match.Length);
        return true;
#endif
    }

    private bool Finish()
    {
        _done = true;
        _current = default;
        return false;
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <summary>Does nothing.</summary>
    public readonly void Dispose()
    {
    }
}

/// <summary>The text between the matches of a regex in a <see cref="Stringlet"/>, as views over the same source string.</summary>
public readonly struct RegexSplitEnumerable : IEnumerable<Stringlet>
{
    private readonly Regex _regex;
    private readonly Stringlet _source;
    private readonly int _count;

    internal RegexSplitEnumerable(Regex regex, Stringlet source, int count)
    {
        _regex = regex;
        _source = source;
        _count = count;
    }

    /// <summary>Returns the enumerator.</summary>
    public RegexSplitEnumerator GetEnumerator() => new(_regex, _source, _count);

    internal Stringlet[] ToArray()
    {
        // Collect into a pooled array and copy out the exact result: no List and no growth arrays left behind
        // (change perf-parity-round-1). On .NET 7+ one EnumerateMatches pass finds every match, which yields the same
        // matches as the enumerator's restart-per-match search.
#if NET7_0_OR_GREATER
        Stringlet source = _source.IsNull ? Stringlet.Empty : _source;
        ReadOnlySpan<char> input = source.AsSpan();
        Regex.ValueMatchEnumerator matches = _regex.EnumerateMatches(input);
        // No match, or room for one piece only: the whole view, without renting the pooled array.
        if (_count == 1 || !matches.MoveNext()) return [source];
#else
        Stringlet source = _source.IsNull ? Stringlet.Empty : _source;
        if (_count == 1) return [source];
        // This treats the range as the whole input, and NextMatch keeps the range.
        Match match = _regex.Match(source.OriginalString!, source.Start, source.Length);
        if (!match.Success) return [source];
#endif
        Stringlet[] buffer = System.Buffers.ArrayPool<Stringlet>.Shared.Rent(16);
        int n = 0;
        try
        {
#if NET7_0_OR_GREATER
            bool rightToLeft = _regex.RightToLeft;
            int position = rightToLeft ? input.Length : 0;
            do
            {
                ValueMatch match = matches.Current;
                if (_count != 0 && n >= _count - 1) break;
                if (rightToLeft)
                {
                    int end = match.Index + match.Length;
                    Add(ref buffer, ref n, source.SliceUnchecked(end, position - end));
                    position = match.Index;
                }
                else
                {
                    Add(ref buffer, ref n, source.SliceUnchecked(position, match.Index - position));
                    position = match.Index + match.Length;
                }
            }
            while (matches.MoveNext());
            Add(ref buffer, ref n, rightToLeft ? source.SliceUnchecked(0, position) : source.SliceUnchecked(position, input.Length - position));
#else
            string text = source.OriginalString!;
            bool rightToLeft = _regex.RightToLeft;
            int start = source.Start, end = start + source.Length, position = rightToLeft ? end : start;
            do
            {
                int from = match.Index, to = from + match.Length;
                Add(ref buffer, ref n, rightToLeft ? new Stringlet(text, to, position - to) : new Stringlet(text, position, from - position));
                position = rightToLeft ? from : to;
                if (_count != 0 && n >= _count - 1) break;
                match = match.NextMatch();
            }
            while (match.Success);
            Add(ref buffer, ref n, rightToLeft ? new Stringlet(text, start, position - start) : new Stringlet(text, position, end - position));
#endif
            var result = new Stringlet[n];
            Array.Copy(buffer, result, n);
            return result;
        }
        finally
        {
            System.Buffers.ArrayPool<Stringlet>.Shared.Return(buffer, clearArray: true);
        }

        static void Add(ref Stringlet[] buffer, ref int n, Stringlet piece)
        {
            if (n == buffer.Length)
            {
                Stringlet[] bigger = System.Buffers.ArrayPool<Stringlet>.Shared.Rent(buffer.Length * 2);
                Array.Copy(buffer, bigger, n);
                System.Buffers.ArrayPool<Stringlet>.Shared.Return(buffer, clearArray: true);
                buffer = bigger;
            }
            buffer[n++] = piece;
        }
    }

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the text between the matches of a regex in a <see cref="Stringlet"/>.</summary>
public struct RegexSplitEnumerator : IEnumerator<Stringlet>
{
    private RegexMatchEnumerator _matches;
    private readonly Stringlet _source;
    private readonly bool _rightToLeft;
    private readonly int _count;   // 0 = no limit
    private int _emitted;
    private int _position;         // left to right: start of the next piece; right to left: its end
    private bool _done;
    private Stringlet _current;

    internal RegexSplitEnumerator(Regex regex, Stringlet source, int count)
    {
        _matches = new RegexMatchEnumerator(regex, source);
        _source = source.IsNull ? Stringlet.Empty : source;
        _rightToLeft = regex.RightToLeft;
        _count = count;
        _emitted = 0;
        _position = _rightToLeft ? _source.Length : 0;
        _done = false;
        _current = default;
    }

    /// <summary>Gets the current piece.</summary>
    public readonly Stringlet Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Advances to the next piece.</summary>
    public bool MoveNext()
    {
        if (_done) return false;
        if ((_count == 0 || _emitted < _count - 1) && _matches.MoveNext())
        {
            Stringlet match = _matches.Current;
            int index = match.Start - _source.Start;
            if (_rightToLeft)
            {
                int end = index + match.Length;
                _current = _source.SliceUnchecked(end, _position - end);
                _position = index;
            }
            else
            {
                _current = _source.SliceUnchecked(_position, index - _position);
                _position = index + match.Length;
            }
            _emitted++;
            return true;
        }
        _current = _rightToLeft ? _source.SliceUnchecked(0, _position) : _source.SliceUnchecked(_position, _source.Length - _position);
        _done = true;
        return true;
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <summary>Does nothing.</summary>
    public readonly void Dispose()
    {
    }
}

/// <summary>
/// <see cref="Regex.IsMatch(string)"/> and <c>Count</c> for a <see cref="Stringlet"/> input on every target. On net8.0
/// and later the runtime's span overloads are chosen for <c>regex.IsMatch(s)</c>, with the same result.
/// </summary>
/// <example>
/// <code>
/// var digits = new Regex(@"\d+");
/// Stringlet text = "a1 b22 c333";
/// Console.WriteLine(digits.Count(text)); // 3
/// Console.WriteLine(digits.IsMatch(text.Left(1))); // False
/// </code>
/// </example>
public static class StringletRegexExtensions
{
    /// <summary>Returns whether <paramref name="regex"/> matches in <paramref name="input"/>, treated as the whole input.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    public static bool IsMatch(this Regex regex, Stringlet input)
    {
        if (regex is null) ThrowHelper.ThrowArgumentNull(nameof(regex));
#if NET7_0_OR_GREATER
        return regex.IsMatch(input.AsSpan());
#else
        return regex.Match(input.OriginalString ?? "", input.Start, input.Length).Success;
#endif
    }

    /// <summary>Returns the number of matches of <paramref name="regex"/> in <paramref name="input"/>, treated as the whole input.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="regex"/> is null.</exception>
    public static int Count(this Regex regex, Stringlet input)
    {
        if (regex is null) ThrowHelper.ThrowArgumentNull(nameof(regex));
#if NET7_0_OR_GREATER
        return regex.Count(input.AsSpan());
#else
        int count = 0;
        for (Match m = regex.Match(input.OriginalString ?? "", input.Start, input.Length); m.Success; m = m.NextMatch()) count++;
        return count;
#endif
    }
}
