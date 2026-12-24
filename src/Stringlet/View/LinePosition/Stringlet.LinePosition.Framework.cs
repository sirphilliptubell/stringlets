#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

// On .NET Framework, indexing or searching a portable span costs a call per character or per line. These loops read the
// pinned string instead, checked once against the string held in the parameter so a torn view can't read past it. They
// skip eight characters at a time while all of them are above '\r'.
public readonly partial struct Stringlet
{
    // For four characters in a ulong x, ((x - BelowLineBreaks) & ~x & HighBits) is zero only when all are above '\r'
    // (or have their top bit set). Otherwise there may be a break, and the characters are checked one by one.
    private const ulong BelowLineBreaks = 0x000E_000E_000E_000EUL;
    private const ulong HighBits = 0x8000_8000_8000_8000UL;

    /// <summary><see cref="GetLinePosition"/> for a view that starts at <paramref name="start"/>.</summary>
    private static unsafe (int LineIndex, int ColumnIndex) ShortLinePosition(string value, int start)
    {
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        int line = 0, lineStart = 0, i = 0;
        fixed (char* p = value)
        {
            while (i < start)
            {
                while (start - i >= 8)
                {
                    ulong x = *(ulong*)(p + i), y = *(ulong*)(p + i + 4);
                    if (((((x - BelowLineBreaks) & ~x) | ((y - BelowLineBreaks) & ~y)) & HighBits) != 0) break;
                    i += 8;
                }
                if (start - i >= 4)
                {
                    ulong x = *(ulong*)(p + i);
                    if (((x - BelowLineBreaks) & ~x & HighBits) == 0) i += 4;
                }
                int end = start - i < 4 ? start : i + 4;
                for (; i < end; i++)
                {
                    char c = p[i];
                    if (c > '\r') continue;
                    // \r\n is one break, counted at its \n; when that \n starts the view, the break is not before it.
                    if (c == '\n' || (c == '\r' && (i + 1 >= value.Length || p[i + 1] != '\n')))
                    {
                        line++;
                        lineStart = i + 1;
                    }
                }
            }
        }
        return (line, start - lineStart);
    }

    /// <summary>
    /// <see cref="GetLineIndex"/> for a view that starts at <paramref name="start"/>. Eight characters with a '\n' but no
    /// '\r' are counted arithmetically: with short lines, a branch per break costs more than the skipping saves.
    /// </summary>
    private static unsafe int ShortLineIndex(string value, int start)
    {
        const ulong Ones = 0x0001_0001_0001_0001UL, LowBits = ~HighBits;
        const ulong CarriageReturns = 0x000D_000D_000D_000DUL, LineFeeds = 0x000A_000A_000A_000AUL;
        if (start == 0) return 0; // before pinning: a view of the whole string or its beginning
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        int line = 0, i = 0;
        fixed (char* p = value)
        {
            for (; start - i >= 8; i += 8)
            {
                ulong x = *(ulong*)(p + i), y = *(ulong*)(p + i + 4);
                if (((((x - BelowLineBreaks) & ~x) | ((y - BelowLineBreaks) & ~y)) & HighBits) == 0) continue;
                ulong xr = x ^ CarriageReturns, yr = y ^ CarriageReturns;
                if (((((xr - Ones) & ~xr) | ((yr - Ones) & ~yr)) & HighBits) != 0)
                {
                    for (int j = i; j < i + 8; j++)
                    {
                        char c = p[j];
                        // \r\n is one break, counted at its \n; when that \n starts the view, the break is not before it.
                        if (c == '\n' || (c == '\r' && (j + 1 >= value.Length || p[j + 1] != '\n'))) line++;
                    }
                    continue;
                }
                // The top bit of each character that is '\n', exactly (no borrow or carry between characters).
                x ^= LineFeeds;
                y ^= LineFeeds;
                x = ~(((x & LowBits) + LowBits) | x | LowBits);
                y = ~(((y & LowBits) + LowBits) | y | LowBits);
                line += (int)((((x >> 15) + (y >> 15)) * Ones) >> 48);
            }
            for (; i < start; i++)
            {
                char c = p[i];
                if (c == '\n' || (c == '\r' && (i + 1 >= value.Length || p[i + 1] != '\n'))) line++;
            }
        }
        return line;
    }
}
#endif
