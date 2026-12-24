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
    /// <example>
    /// <code>
    /// Stringlet two = "one two three".AsStringlet(4, 3);
    /// Console.WriteLine(two.Preceding); // "one "
    /// </code>
    /// </example>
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
    /// <example>
    /// <code>
    /// Stringlet two = "one two three".AsStringlet(4, 3);
    /// Console.WriteLine(two.Following); // " three"
    /// </code>
    /// </example>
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
    /// <example>
    /// <code>
    /// Stringlet pair = "key=value";
    /// Console.WriteLine(pair.Before('=').SharesSourceWith(pair.After('='))); // True
    /// Console.WriteLine(pair.SharesSourceWith("key=value".ToUpper())); // False
    /// </code>
    /// </example>
    public bool SharesSourceWith(Stringlet other) => _value is not null && ReferenceEquals(_value, other._value);

    #endregion

    #region Through / Until / GapTo

    /// <summary>
    /// Returns the view of the shared source string from the start of this view to the end of <paramref name="other"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is over a different string object.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="other"/> ends before this view starts.</exception>
    /// <example>
    /// <code>
    /// Stringlet code = "if (x) { y }";
    /// Stringlet open = code.Slice(3, 1), close = code.Slice(5, 1);
    /// Console.WriteLine(open.Through(close)); // (x)
    /// </code>
    /// </example>
    public Stringlet Through(Stringlet other) => RangeOrThrow(other, RangeKind.Through);

    /// <summary>
    /// Returns the view of the shared source string from the start of this view to the start of <paramref name="other"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is over a different string object.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="other"/> starts before this view starts.</exception>
    /// <example>
    /// <code>
    /// Stringlet code = "if (x) { y }";
    /// Stringlet open = code.Slice(3, 1), close = code.Slice(5, 1);
    /// Console.WriteLine(open.Until(close)); // (x
    /// </code>
    /// </example>
    public Stringlet Until(Stringlet other) => RangeOrThrow(other, RangeKind.Until);

    /// <summary>
    /// Returns the view of the shared source string from the end of this view to the start of <paramref name="other"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is over a different string object.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="other"/> starts before this view ends.</exception>
    /// <example>
    /// <code>
    /// Stringlet pair = "name: value";
    /// Console.WriteLine($"[{pair.Before(':').GapTo(pair.After(' '))}]"); // [: ]
    /// </code>
    /// </example>
    public Stringlet GapTo(Stringlet other) => RangeOrThrow(other, RangeKind.Gap);

    /// <summary>
    /// Like <see cref="Through"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet pair = "a-b";
    /// Console.WriteLine(pair.Left(1).TryThrough(pair.Right(1), out Stringlet all)); // True
    /// Console.WriteLine(all); // a-b
    /// Console.WriteLine(pair.TryThrough("other", out _)); // False (not the same source string)
    /// </code>
    /// </example>
    public bool TryThrough(Stringlet other, out Stringlet result) => TryRange(other, RangeKind.Through, out result);

    /// <summary>
    /// Like <see cref="Until"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet pair = "a-b";
    /// Console.WriteLine(pair.Left(1).TryUntil(pair.Right(1), out Stringlet head)); // True
    /// Console.WriteLine(head); // a-
    /// </code>
    /// </example>
    public bool TryUntil(Stringlet other, out Stringlet result) => TryRange(other, RangeKind.Until, out result);

    /// <summary>
    /// Like <see cref="GapTo"/>, but returns <see langword="false"/>, with <paramref name="result"/> the null state,
    /// instead of throwing: when either view is the null state, they are over different strings, or out of order.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet pair = "left|right";
    /// Console.WriteLine(pair.Before('|').TryGapTo(pair.After('|'), out Stringlet gap)); // True
    /// Console.WriteLine(gap); // |
    /// </code>
    /// </example>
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
