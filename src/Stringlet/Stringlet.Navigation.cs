using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Views relative to a Stringlet's position in its source string (spec: source-navigation). These depend on where a
// Stringlet came from, not only on its text: copies (Detach, StringletPool, StringletDictionary) have no surroundings.
public readonly partial struct Stringlet
{
    #region Preceding / Following

    /// <summary>
    /// Gets the text of <see cref="OriginalString"/> before this view, as a view over the same string: the empty view at
    /// position 0 when this view starts at the start, and the null state for the null state.
    /// </summary>
    /// <remarks>Equal Stringlets can have different surroundings; a copy made by <see cref="Detach()"/> has none.</remarks>
    public Stringlet Preceding
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => CreateUnchecked(_value, 0, _start);
    }

    /// <summary>
    /// Gets the text of <see cref="OriginalString"/> after this view, as a view over the same string: the empty view at
    /// the end when this view ends at the end, and the null state for the null state.
    /// </summary>
    /// <remarks>Equal Stringlets can have different surroundings; a copy made by <see cref="Detach()"/> has none.</remarks>
    public Stringlet Following
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            int end = _start + _length;
            return CreateUnchecked(_value, end, _value is null ? 0 : _value.Length - end);
        }
    }

    /// <summary>
    /// Returns whether this view and <paramref name="other"/> are over the same string object (compared by reference),
    /// which <see cref="Through"/>, <see cref="Until"/> and <see cref="GapTo"/> require. False when either is the null
    /// state, and for equal text in different string objects.
    /// </summary>
    public bool SharesSourceWith(Stringlet other) => _value is not null && ReferenceEquals(_value, other._value);

    #endregion

    #region GetLineIndex / GetLinePosition

    /// <summary>
    /// Returns the zero-based line this view starts on in <see cref="OriginalString"/>: the number of line breaks before
    /// it. Line breaks are <c>\r\n</c>, <c>\r</c> and <c>\n</c>, with <c>\r\n</c> counted once, as
    /// <see cref="System.IO.TextReader.ReadLine"/> reads them.
    /// </summary>
    /// <remarks>
    /// Each call reads the source text before this view, so call it when reporting a position, not for every token. Lines
    /// from <see cref="ReadLines(System.IO.TextReader)"/> are numbered within their block, and copies (<see cref="Detach()"/>,
    /// pools, dictionaries) and the null state are on line 0.
    /// </remarks>
    public int GetLineIndex() => GetLinePosition().LineIndex;

    /// <summary>
    /// Returns the zero-based line and column this view starts at in <see cref="OriginalString"/>. The line is
    /// <see cref="GetLineIndex"/>; the column is the number of UTF-16 characters since the end of the last line break
    /// before this view (or since the start of the string). Add 1 to each for the one-based numbers editors show.
    /// </summary>
    /// <remarks><inheritdoc cref="GetLineIndex" path="/remarks"/></remarks>
    public (int LineIndex, int ColumnIndex) GetLinePosition()
    {
        if (_value is null) return (0, 0);
        ReadOnlySpan<char> before = _value.AsSpan(0, _start);
        int line = 0, lineStart = 0;
        while (true)
        {
            int found = before.Slice(lineStart).IndexOfAny('\r', '\n');
            if (found < 0) break;
            int end = lineStart + found + 1; // just past the break
            if (before[end - 1] == '\r' && end < _value.Length && _value[end] == '\n')
            {
                // \r\n is one break. When this view starts at the \n, the break ends inside the view: not before it.
                if (end == _start) break;
                end++;
            }
            line++;
            lineStart = end;
        }
        return (line, _start - lineStart);
    }

    #endregion

    #region Through / Until / GapTo

    /// <summary>
    /// Returns the view of the shared source string from the start of this view to the end of <paramref name="other"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is over a different string object.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="other"/> ends before this view starts.</exception>
    public Stringlet Through(Stringlet other) => RangeOrThrow(other, RangeKind.Through);

    /// <summary>
    /// Returns the view of the shared source string from the start of this view to the start of <paramref name="other"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is over a different string object.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="other"/> starts before this view starts.</exception>
    public Stringlet Until(Stringlet other) => RangeOrThrow(other, RangeKind.Until);

    /// <summary>
    /// Returns the view of the shared source string from the end of this view to the start of <paramref name="other"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is over a different string object.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="other"/> starts before this view ends.</exception>
    public Stringlet GapTo(Stringlet other) => RangeOrThrow(other, RangeKind.Gap);

    /// <summary>
    /// Like <see cref="Through"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    public bool TryThrough(Stringlet other, out Stringlet result) => TryRange(other, RangeKind.Through, out result);

    /// <summary>
    /// Like <see cref="Until"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    public bool TryUntil(Stringlet other, out Stringlet result) => TryRange(other, RangeKind.Until, out result);

    /// <summary>
    /// Like <see cref="GapTo"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    public bool TryGapTo(Stringlet other, out Stringlet result) => TryRange(other, RangeKind.Gap, out result);

    private enum RangeKind { Through, Until, Gap }

    internal enum RangeStatus { Ok, NullOther, DifferentSource, OutOfOrder }

    // The one place the three ranges are defined, so the throwing and Try forms can't disagree.
    private RangeStatus ComputeRange(Stringlet other, RangeKind kind, out int start, out int end)
    {
        start = end = 0;
        if (other._value is null) return RangeStatus.NullOther;
        if (!ReferenceEquals(_value, other._value)) return RangeStatus.DifferentSource;
        int thisEnd = _start + _length, otherEnd = other._start + other._length;
        switch (kind)
        {
            case RangeKind.Through:
                if (otherEnd < _start) return RangeStatus.OutOfOrder;
                start = _start; end = otherEnd;
                break;
            case RangeKind.Until:
                if (other._start < _start) return RangeStatus.OutOfOrder;
                start = _start; end = other._start;
                break;
            default:
                if (other._start < thisEnd) return RangeStatus.OutOfOrder;
                start = thisEnd; end = other._start;
                break;
        }
        return RangeStatus.Ok;
    }

    private bool TryRange(Stringlet other, RangeKind kind, out Stringlet result)
    {
        if (_value is null || ComputeRange(other, kind, out int start, out int end) != RangeStatus.Ok)
        {
            result = default;
            return false;
        }
        result = CreateUnchecked(_value, start, end - start);
        return true;
    }

    private Stringlet RangeOrThrow(Stringlet other, RangeKind kind)
    {
        RangeStatus status = ComputeRange(other, kind, out int start, out int end);
        if (status != RangeStatus.Ok)
            ThrowHelper.ThrowRange(status, kind == RangeKind.Through ? nameof(Through) : kind == RangeKind.Until ? nameof(Until) : nameof(GapTo));
        return CreateUnchecked(_value, start, end - start);
    }

    #endregion
}
