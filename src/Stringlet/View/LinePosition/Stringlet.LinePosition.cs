using System;

namespace Stringlets;

// Where a Stringlet starts in its source string, as a line and column (spec: source-navigation).
public readonly partial struct Stringlet
{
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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: its loop beats the searches at every length, not only near the start.
        if (!DictionaryHashing.RuntimeHashes) return ShortLineIndex(_value, _start);
#endif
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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (_start == 0) return (0, 0); // a view of the whole string or its beginning
        if (!DictionaryHashing.RuntimeHashes) return ShortLinePosition(_value, _start); // as in GetLineIndex
#endif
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
    // crossover: .NET 10 vectorizes short spans better than .NET 8, so its crossovers come much sooner. The last two
    // are from .NET Framework; .NET 6 was not swept.
#if NET10_0_OR_GREATER
    private const int ShortLineIndexPrefix = 8;      // Contains + Count
    private const int ShortLinePositionPrefix = 15;  // Contains + Count + LastIndexOf
#elif NET8_0_OR_GREATER
    private const int ShortLineIndexPrefix = 25;
    private const int ShortLinePositionPrefix = 41;
#else
    private const int ShortLineIndexPrefix = 12;
    private const int ShortLinePositionPrefix = 6;
#endif

#if !STRINGLET_UNSAFE || NETCOREAPP3_0_OR_GREATER
    /// <summary><see cref="GetLinePosition"/> for a view that starts at <paramref name="start"/> &lt; <see cref="ShortLinePositionPrefix"/>.</summary>
    private static (int LineIndex, int ColumnIndex) ShortLinePosition(string value, int start)
    {
        int line = 0, lineStart = 0;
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
        return (line, start - lineStart);
    }

    /// <summary><see cref="GetLineIndex"/> for a view that starts at <paramref name="start"/> &lt; <see cref="ShortLineIndexPrefix"/>.</summary>
    private static int ShortLineIndex(string value, int start)
    {
        int line = 0;
        ReadOnlySpan<char> before = value.AsSpan(0, start);
        for (int i = 0; i < before.Length; i++)
        {
            char c = before[i];
            // \r\n is one break, counted at its \n; when that \n starts the view, the break is not before it.
            if (c == '\n' || (c == '\r' && (i + 1 >= value.Length || value[i + 1] != '\n'))) line++;
        }
        return line;
    }
#endif
}
