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
    /// which <see cref="Through"/>, <see cref="Until"/> and <see cref="Between"/> require. False when either is the null
    /// state, and for equal text in different string objects.
    /// </summary>
    public bool SharesSourceWith(Stringlet other) => _value is not null && ReferenceEquals(_value, other._value);

    #endregion

    #region Through / Until / Between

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
    public Stringlet Between(Stringlet other) => RangeOrThrow(other, RangeKind.Between);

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
    /// Like <see cref="Between"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    public bool TryBetween(Stringlet other, out Stringlet result) => TryRange(other, RangeKind.Between, out result);

    private enum RangeKind { Through, Until, Between }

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
            ThrowHelper.ThrowRange(status, kind == RangeKind.Through ? nameof(Through) : kind == RangeKind.Until ? nameof(Until) : nameof(Between));
        return CreateUnchecked(_value, start, end - start);
    }

    #endregion
}
