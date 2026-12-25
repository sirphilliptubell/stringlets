#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// The last of one to three characters in this view, or -1, as <see cref="FindPinned(char, char, char, int)"/> finds the
    /// first. With fewer than three, <paramref name="c"/> repeats <paramref name="b"/>. The fields are copied to locals and checked
    /// against their own string, so a torn view can't read past it.
    /// </summary>
    private unsafe int FindLastPinned(char a, char b, char c)
    {
        string text = _value!;
        int start = _start, i = _length; // the positions before i are still to be searched
        CheckRange(text, start, i);
        int end = Math.Max(i - PinnedAnyScan, 0);
        fixed (char* p = text)
        {
            char* s = p + start;
            // (x - EachChar) & ~x has a character's top bit set only when some character of x is 0.
            ulong allA = a * EachChar, allB = b * EachChar, allC = c * EachChar;
            while (i > end)
            {
                for (; i - end >= 4; i -= 4)
                {
                    ulong u = *(ulong*)(s + i - 4), x = u ^ allA, y = u ^ allB, z = u ^ allC;
                    if (((((x - EachChar) & ~x) | ((y - EachChar) & ~y) | ((z - EachChar) & ~z)) & ~LowBits) != 0) break;
                }
                int stop = i - end < 4 ? end : i - 4;
                while (i > stop)
                {
                    char v = s[--i];
                    if (v == a || v == b || v == c) return i;
                }
            }
            return i == 0 ? -1 : LastIndexOfAnyPinned(s, i, a, b, c);
        }
    }

    // Out of line, so the search above has no span locals for .NET Framework to clear on every call.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int LastIndexOfAnyPinned(char* s, int length, char a, char b, char c)
    {
        var rest = new ReadOnlySpan<char>(s, length);
        return b == c ? rest.LastIndexOfAny(a, b) : rest.LastIndexOfAny(a, b, c);
    }
}
#endif
