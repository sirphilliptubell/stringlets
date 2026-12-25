#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System.Runtime.CompilerServices;

namespace Stringlets;

// On .NET Framework, indexing or searching a portable span costs a call per character or per line. These read the pinned
// string instead, checked once against the string held in the parameter so a torn view can't read past it.
public readonly partial struct Stringlet
{
    // For four characters in a ulong x, ((x - BelowLineBreaks) & ~x & HighBits) is zero only when all are above '\r'
    // (or have their top bit set). Otherwise there may be a break.
    private const ulong BelowLineBreaks = 0x000E_000E_000E_000EUL;
    private const ulong HighBits = 0x8000_8000_8000_8000UL;

    /// <summary><see cref="GetLinePosition"/> for a view that starts at <paramref name="start"/>.</summary>
    private static unsafe (int LineIndex, int ColumnIndex) ShortLinePosition(string value, int start)
    {
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        int line, lineStart;
        fixed (char* p = value) line = CountLines(p, start, true, out lineStart);
        return (line, start - lineStart);
    }

    /// <summary><see cref="GetLineIndex"/> for a view that starts at <paramref name="start"/>.</summary>
    private static unsafe int ShortLineIndex(string value, int start)
    {
        if (start == 0) return 0; // before pinning: a view of the whole string or its beginning
        if ((uint)start > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        fixed (char* p = value) return CountLines(p, start, false, out _);
    }

    /// <summary>
    /// The line breaks before <paramref name="start"/> in the pinned string at <paramref name="p"/> and, if
    /// <paramref name="position"/>, where the last line starts. It skips eight characters at a time while all of them are above
    /// '\r', and counts the others without a branch per break, which costs more with short lines than the skipping saves.
    /// <c>\r\n</c> is one break, counted at its <c>\n</c>; when that <c>\n</c> starts the view, the break is not before it.
    /// Reading the character at <paramref name="start"/> is fine: at the end of a string it is '\0'.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)] // each caller gets the code for its value of position
    private static unsafe int CountLines(char* p, int start, bool position, out int lineStart)
    {
        const ulong Ones = 0x0001_0001_0001_0001UL;
        const ulong CarriageReturns = 0x000D_000D_000D_000DUL, LineFeeds = 0x000A_000A_000A_000AUL;
        int line = 0, i = 0, last = 0;
        ulong lastX = 0, lastY = 0; // the breaks in the last eight characters that have any; those end at `last`
        for (; start - i >= 8; i += 8)
        {
            ulong x = *(ulong*)(p + i), y = *(ulong*)(p + i + 4);
            if (((((x - BelowLineBreaks) & ~x) | ((y - BelowLineBreaks) & ~y)) & HighBits) == 0) continue;
            ulong xr = x ^ CarriageReturns, yr = y ^ CarriageReturns;
            bool hasReturn = ((((xr - Ones) & ~xr) | ((yr - Ones) & ~yr)) & HighBits) != 0;
            x = ZeroCharacters(x ^ LineFeeds);
            y = ZeroCharacters(y ^ LineFeeds);
            if (hasReturn)
            {
                // Also each '\r' whose next character isn't '\n'.
                ulong next = p[i + 8] == '\n' ? 1UL << 63 : 0;
                x |= ZeroCharacters(xr) & ~((x >> 16) | (y << 48));
                y |= ZeroCharacters(yr) & ~((y >> 16) | next);
            }
            if (position && (x | y) != 0)
            {
                lastX = x;
                lastY = y;
                last = i + 8;
            }
            line += (int)((((x >> 15) + (y >> 15)) * Ones) >> 48);
        }
        lineStart = 0;
        if (position && last != 0)
        {
            // The breaks at or before the last one, as bits from it down, tell how far into its four characters it is.
            ulong bits = lastY != 0 ? lastY : lastX;
            bits |= bits >> 16;
            bits |= bits >> 32;
            lineStart = last - (lastY != 0 ? 4 : 8) + (int)(((bits >> 15) * Ones) >> 48);
        }
        for (; i < start; i++)
        {
            char c = p[i];
            if (c == '\n' || (c == '\r' && p[i + 1] != '\n'))
            {
                line++;
                if (position) lineStart = i + 1;
            }
        }
        return line;
    }

    /// <summary>The top bit of each of the four characters that is 0, exactly: no borrow or carry between characters.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong ZeroCharacters(ulong x) => ~(((x & ~HighBits) + ~HighBits) | x | ~HighBits);
}
#endif
