#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Up to this many positions, the search tries them all from the pinned string.</summary>
    private const int PinnedIgnoreCaseLimit = 128;

    /// <summary>With more, it tries this many before it goes on with <c>IndexOfAny</c>, which is vectorized.</summary>
    private const int PinnedIgnoreCaseScan = 16;

    /// <summary>The characters that aren't ASCII, in four at once.</summary>
    private const ulong AboveAscii = 0xFF80 * EachChar;

    /// <summary>
    /// The first match of <paramref name="value"/>, which isn't empty, in a range of this view, ignoring case, or -1. Returns
    /// false when it reads a character outside ASCII in either text, because runtimes fold those in different ways. What
    /// follows a match can't change the answer, so it isn't read. The ranges are checked against the strings held in locals.
    /// </summary>
    private unsafe bool TryIndexOfAsciiIgnoreCaseFramework(in Stringlet value, int startIndex, int count, out int index)
    {
        string text = _value!, sought = value._value!;
        int start = _start, length = _length, soughtStart = value._start, soughtLength = value._length;
        CheckRange(text, start, length);
        CheckRange(sought, soughtStart, soughtLength);
        if ((uint)startIndex > (uint)length || (uint)count > (uint)(length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        index = -1;
        fixed (char* p = text)
        fixed (char* q = sought)
        {
            char* s = p + start + startIndex, t = q + soughtStart;
            if (!IsAsciiPinned(t, soughtLength)) return false;
            int starts = Math.Max(count - soughtLength + 1, 0); // positions a match can start at
            char a = *t, b = IsAsciiLetter(a) ? (char)(a ^ 0x20) : a;
            ulong allA = a * EachChar, allB = b * EachChar;
            int i = 0, end = starts > PinnedIgnoreCaseLimit ? PinnedIgnoreCaseScan : starts;
            while (i < end)
            {
                for (; end - i >= 4; i += 4)
                {
                    // (x - EachChar) & ~x has a character's top bit set only when some character of x is 0.
                    ulong u = *(ulong*)(s + i), x = u ^ allA, y = u ^ allB;
                    if ((u & AboveAscii) != 0) return false;
                    if (((((x - EachChar) & ~x) | ((y - EachChar) & ~y)) & ~LowBits) != 0) break;
                }
                int stop = end - i < 4 ? end : i + 4;
                for (; i < stop; i++)
                {
                    char c = s[i];
                    if (c > 0x7F) return false;
                    if (c != a && c != b) continue;
                    int match = MatchIgnoreCase(s + i, t, soughtLength);
                    if (match < 0) return false;
                    if (match == 0) continue;
                    index = startIndex + i;
                    return true;
                }
            }
            while (i < starts)
            {
                int found = a == b ? IndexOfPinned(s, i, starts, a) : IndexOfAnyPinned(s, i, starts, a, b, b);
                if (found < 0) break;
                if (!IsAsciiPinned(s + i, found - i)) return false;
                i = found;
                int match = MatchIgnoreCase(s + i, t, soughtLength);
                if (match < 0) return false;
                if (match > 0)
                {
                    index = startIndex + i;
                    return true;
                }
                i++;
            }
            // No match, if the rest is ASCII too.
            return IsAsciiPinned(s + i, count - i);
        }
    }

    /// <summary>
    /// As <see cref="TryIndexOfAsciiIgnoreCaseFramework"/>, for the last match, going back from the end of the range. What
    /// comes before that match doesn't matter in short text. It has no vectorized part: going back, .NET Framework has none that is faster.
    /// </summary>
    private unsafe bool TryLastIndexOfAsciiIgnoreCaseFramework(in Stringlet value, int startIndex, int count, out int index)
    {
        string text = _value!, sought = value._value!;
        int start = _start, length = _length, soughtStart = value._start, soughtLength = value._length;
        CheckRange(text, start, length);
        CheckRange(sought, soughtStart, soughtLength);
        if ((uint)startIndex > (uint)length || (uint)count > (uint)(length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        index = -1;
        fixed (char* p = text)
        fixed (char* q = sought)
        {
            char* s = p + start + startIndex, t = q + soughtStart;
            if (!IsAsciiPinned(t, soughtLength)) return false;
            int i = Math.Max(count - soughtLength + 1, 0); // positions a match can start at, not yet tried
            // Long text is checked whole first, which is faster than finding out at the end of the loop.
            int from = i > PinnedIgnoreCaseLimit ? 0 : i;
            if (!IsAsciiPinned(s + from, count - from)) return false;
            char a = *t, b = IsAsciiLetter(a) ? (char)(a ^ 0x20) : a;
            ulong allA = a * EachChar, allB = b * EachChar;
            while (i > 0)
            {
                for (; i >= 4; i -= 4)
                {
                    ulong u = *(ulong*)(s + i - 4), x = u ^ allA, y = u ^ allB;
                    if ((u & AboveAscii) != 0) return false;
                    if (((((x - EachChar) & ~x) | ((y - EachChar) & ~y)) & ~LowBits) != 0) break;
                }
                int stop = Math.Max(i - 4, 0);
                while (i > stop)
                {
                    char c = s[--i];
                    if (c > 0x7F) return false;
                    if (c != a && c != b) continue;
                    // Everything from here to the end is ASCII, so this can't be -1.
                    if (MatchIgnoreCase(s + i, t, soughtLength) <= 0) continue;
                    index = startIndex + i;
                    return true;
                }
            }
            return true;
        }
    }

    private static unsafe bool IsAsciiPinned(char* s, int length)
    {
        ulong any = 0;
        int i = 0;
        for (; length - i >= 16; i += 16)
        {
            ulong* x = (ulong*)(s + i);
            any |= x[0] | x[1] | x[2] | x[3];
        }
        for (; length - i >= 4; i += 4) any |= *(ulong*)(s + i);
        for (; i < length; i++) any |= s[i];
        return (any & AboveAscii) == 0;
    }

    /// <summary>1 when the text at <paramref name="s"/> matches the ASCII text at <paramref name="t"/> ignoring case, 0 when it doesn't, -1 when it reaches a character outside ASCII first.</summary>
    private static unsafe int MatchIgnoreCase(char* s, char* t, int length)
    {
        for (int i = 0; i < length; i++)
        {
            char c = s[i], d = t[i];
            if (c == d) continue;
            if (c > 0x7F) return -1;
            if ((c | 0x20) != (d | 0x20) || !IsAsciiLetter(c)) return 0;
        }
        return 1;
    }
}
#endif
