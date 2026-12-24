#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System.Runtime.CompilerServices;

namespace Stringlets;

/// <summary>
/// Searches for line endings on .NET Framework, over characters the caller has pinned and checked. Four characters at a time
/// are skipped when none of them can end a line.
/// </summary>
internal static unsafe class NewLineSearch
{
    private const ulong Each = 0x0001_0001_0001_0001UL, NonAscii = 0xFF80 * Each, Bit7 = 0x80 * Each;

    /// <summary>The index of the first CR, LF, FF, NEL, LS or PS in <c>s[from..end]</c>, or -1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int IndexOf(char* s, int from, int end)
    {
        int i = from;
        while (i < end)
        {
            for (; end - i >= 4; i += 4)
            {
                if (MayHaveNewLine(*(ulong*)(s + i))) break;
            }
            int stop = end - i < 4 ? end : i + 4;
            for (; i < stop; i++)
            {
                if (IsNewLine(s[i])) return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Copies the characters before the next line ending, or before <paramref name="end"/>, to <paramref name="d"/>, which has
    /// room for them. Moves <paramref name="source"/> there and returns the end of the copy.
    /// </summary>
    internal static char* CopyLine(ref char* source, char* end, char* d)
    {
        char* s = source;
        while (s < end)
        {
            for (; end - s >= 4; s += 4, d += 4)
            {
                ulong x = *(ulong*)s;
                if (MayHaveNewLine(x)) break;
                *(ulong*)d = x;
            }
            char* stop = end - s < 4 ? end : s + 4;
            for (; s < stop; s++)
            {
                if (IsNewLine(*s)) goto Done;
                *d++ = *s;
            }
        }
    Done:
        source = s;
        return d;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool MayHaveNewLine(ulong x)
    {
        // ASCII: adding 0x72 sets bit 7 of a character that is 0x0E or more, so above the ones that end a line.
        if ((x & NonAscii) == 0) return ((x + 0x72 * Each) & Bit7) != Bit7;
        // (x - n * Each) & ~x has some character's top bit set exactly when a character of x is below n (up to 0x8000).
        ulong nel = x ^ (0x85 * Each), separator = (x | Each) ^ (0x2029 * Each);
        return ((((x - 0x0E * Each) & ~x) | ((nel - Each) & ~nel) | ((separator - Each) & ~separator)) & (0x8000 * Each)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsNewLine(char c) =>
        c <= '\r' ? c >= '\n' && c != '\v' : c >= '\u0085' && (c == '\u0085' || (c | 1) == '\u2029');
}
#endif
