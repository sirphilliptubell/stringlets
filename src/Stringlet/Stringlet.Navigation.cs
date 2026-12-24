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
    /// <example>
    /// <code>
    /// Stringlet text = "first\nsecond\nthird";
    /// Console.WriteLine(text.After("second\n").GetLineIndex()); // 2
    /// </code>
    /// </example>
    public int GetLineIndex()
    {
        // Counts lines only, without GetLinePosition's column or tuple (on .NET 8 a returned tuple is written in two
        // halves and read back whole, which stalls store forwarding: ~8 ns per call).
        if (_value is null) return 0;
        if (_start < ShortLineIndexPrefix) return ShortLineIndex(_value, _start);
#if NET8_0_OR_GREATER
        ReadOnlySpan<char> before = _value.AsSpan(0, _start);
        if (!before.Contains('\r')) return before.Count('\n');
#endif
        return GetLinePosition().LineIndex;
    }

    /// <summary>
    /// Returns the zero-based line and column this view starts at in <see cref="OriginalString"/>. The line is
    /// <see cref="GetLineIndex"/>; the column is the number of UTF-16 characters since the end of the last line break
    /// before this view (or since the start of the string). Add 1 to each for the one-based numbers editors show.
    /// </summary>
    /// <remarks><inheritdoc cref="GetLineIndex" path="/remarks"/></remarks>
    /// <example>
    /// <code>
    /// Stringlet text = "a = 1\nb = oops";
    /// Stringlet bad = text.Slice(text.IndexOf("oops"), 4);
    /// Console.WriteLine(bad.GetLinePosition()); // (1, 4)
    /// </code>
    /// </example>
    public (int LineIndex, int ColumnIndex) GetLinePosition()
    {
        if (_value is null) return (0, 0);
        // A view near the start: one scalar pass is faster than setting up the three vectorized searches below.
        if (_start < ShortLinePositionPrefix) return ShortLinePosition(_value, _start);
        ReadOnlySpan<char> before = _value.AsSpan(0, _start);
#if NET8_0_OR_GREATER
        // Text with only \n breaks (most text): count them in one vectorized pass (change perf-parity-round-1).
        if (!before.Contains('\r'))
        {
            return (before.Count('\n'), _start - (before.LastIndexOf('\n') + 1));
        }
#endif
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

    // Below these many characters before the view, a scalar loop counts the lines; from there on, the vectorized
    // searches are faster. Measured on x64 with AVX2 by sweeping the start one character at a time around the
    // crossover: .NET 10 vectorizes short spans better than .NET 8, so its crossovers come much sooner. Other targets
    // were not swept and keep 32.
#if NET10_0_OR_GREATER
    private const int ShortLineIndexPrefix = 8;      // Contains + Count
    private const int ShortLinePositionPrefix = 15;  // Contains + Count + LastIndexOf
#elif NET8_0_OR_GREATER
    private const int ShortLineIndexPrefix = 25;
    private const int ShortLinePositionPrefix = 41;
#else
    private const int ShortLineIndexPrefix = 32;
    private const int ShortLinePositionPrefix = 32;
#endif

    /// <summary><see cref="GetLinePosition"/> for a view that starts at <paramref name="start"/> &lt; <see cref="ShortLinePositionPrefix"/>.</summary>
    private static (int LineIndex, int ColumnIndex) ShortLinePosition(string value, int start)
    {
        int line = 0, lineStart = 0;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // On .NET Framework, indexing a portable span costs a call per character: read the pinned string instead,
        // checked once against the string held here so a torn view can't read past it.
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        unsafe
        {
            fixed (char* p = value)
            {
                for (int i = 0; i < start; i++)
                {
                    char c = p[i];
                    if (c == '\n')
                    {
                        line++;
                        lineStart = i + 1;
                    }
                    else if (c == '\r')
                    {
                        if (i + 1 < value.Length && p[i + 1] == '\n') continue;
                        line++;
                        lineStart = i + 1;
                    }
                }
            }
        }
#else
        ReadOnlySpan<char> before = value.AsSpan(0, start); // bounds checked once, not per character
        for (int i = 0; i < before.Length; i++)
        {
            char c = before[i];
            if (c == '\n')
            {
                line++;
                lineStart = i + 1;
            }
            else if (c == '\r')
            {
                // \r\n is one break, counted at its \n; when that \n starts the view, the break is not before it.
                if (i + 1 < value.Length && value[i + 1] == '\n') continue;
                line++;
                lineStart = i + 1;
            }
        }
#endif
        return (line, start - lineStart);
    }

    /// <summary><see cref="GetLineIndex"/> for a view that starts at <paramref name="start"/> &lt; <see cref="ShortLineIndexPrefix"/>.</summary>
    private static int ShortLineIndex(string value, int start)
    {
        int line = 0;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // As in ShortLinePosition: the pinned string, not a portable span, on .NET Framework.
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        unsafe
        {
            fixed (char* p = value)
            {
                for (int i = 0; i < start; i++)
                {
                    char c = p[i];
                    if (c == '\n' || (c == '\r' && (i + 1 >= value.Length || p[i + 1] != '\n'))) line++;
                }
            }
        }
#else
        ReadOnlySpan<char> before = value.AsSpan(0, start);
        for (int i = 0; i < before.Length; i++)
        {
            char c = before[i];
            // \r\n is one break, counted at its \n; when that \n starts the view, the break is not before it.
            if (c == '\n' || (c == '\r' && (i + 1 >= value.Length || value[i + 1] != '\n'))) line++;
        }
#endif
        return line;
    }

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
