#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// The search tries every position from the pinned string until this many in a row don't hold the value's first ASCII character. Then it
    /// goes on with <c>IndexOf</c> or <c>IndexOfAny</c>, which are vectorized, to where the character is next.
    /// </summary>
    private const int PinnedIgnoreCaseLimit = 128;

    /// <summary>In text with more positions than that, <c>IndexOf</c> takes over after this many for a character without case.</summary>
    private const int PinnedIgnoreCaseScan = 16;

    /// <summary>The characters that aren't ASCII, in four at once.</summary>
    private const ulong AboveAscii = 0xFF80 * EachChar;

    /// <summary>
    /// The first match of <paramref name="value"/>, which isn't empty, in a range of this view, ignoring case, or -1. It looks for
    /// the value's first ASCII character, which equals only its two forms, and compares where that stands. Returns false for a value
    /// without one, whatever the text. The ranges are checked against the strings held in locals.
    /// </summary>
    private unsafe bool TryIndexOfIgnoreCaseFramework(in Stringlet value, int startIndex, int count, out int index)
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
            char* t = q + soughtStart;
            int offset = 0;
            while (offset < soughtLength && t[offset] > 0x7F) offset++;
            if (offset == soughtLength) return false;
            char* s = p + start + startIndex, anchor = s + offset;
            int starts = Math.Max(count - soughtLength + 1, 0); // positions a match can start at
            char a = t[offset], b = IsAsciiLetter(a) ? (char)(a ^ 0x20) : a;
            ulong allA = a * EachChar, allB = b * EachChar;
            char* tail = s + soughtLength - 1;
            int lastOfValue = t[soughtLength - 1] | 0x20;
            int i = 0, seen = 0, end = starts <= PinnedIgnoreCaseLimit ? starts : a == b ? PinnedIgnoreCaseScan : PinnedIgnoreCaseLimit;
            while (true)
            {
                while (i < end)
                {
                    for (; end - i >= 4; i += 4)
                    {
                        // (x - EachChar) & ~x has a character's top bit set only when some character of x is 0.
                        ulong u = *(ulong*)(anchor + i), x = u ^ allA, y = u ^ allB;
                        if (((((x - EachChar) & ~x) | ((y - EachChar) & ~y)) & ~LowBits) != 0) break;
                    }
                    int stop = end - i < 4 ? end : i + 4;
                    for (; i < stop; i++)
                    {
                        char c = anchor[i];
                        if (c != a && c != b) continue;
                        seen = i;
                        // Without a call, when the last characters are ASCII and too different.
                        int z = tail[i] | 0x20;
                        if ((z != lastOfValue && (z | lastOfValue) <= 0x7F) || !MatchesIgnoreCase(s + i, t, soughtLength)) continue;
                        index = startIndex + i;
                        return true;
                    }
                }
                if (i >= starts) return true;
                // Where the character stands once it often stands again soon, and each of these searches costs a call.
                if (seen != 0 && seen + PinnedIgnoreCaseLimit > i)
                {
                    end = Math.Min(starts, seen + PinnedIgnoreCaseLimit);
                    continue;
                }
                i = a == b ? IndexOfPinned(anchor, i, starts, a) : IndexOfAnyPinned(anchor, i, starts, a, b, b);
                if (i < 0) return true;
                seen = i;
                end = Math.Min(starts, i + PinnedIgnoreCaseLimit);
            }
        }
    }

    /// <summary>
    /// As <see cref="TryIndexOfIgnoreCaseFramework"/>, for the last match, going back from the end of the range. It has no
    /// vectorized part: going back, .NET Framework has none that is faster.
    /// </summary>
    private unsafe bool TryLastIndexOfIgnoreCaseFramework(in Stringlet value, int startIndex, int count, out int index)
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
            char* t = q + soughtStart;
            int offset = 0;
            while (offset < soughtLength && t[offset] > 0x7F) offset++;
            if (offset == soughtLength) return false;
            char* s = p + start + startIndex, anchor = s + offset;
            int i = Math.Max(count - soughtLength + 1, 0); // positions a match can start at, not yet tried
            char a = t[offset], b = IsAsciiLetter(a) ? (char)(a ^ 0x20) : a;
            ulong allA = a * EachChar, allB = b * EachChar;
            char* tail = s + soughtLength - 1;
            int lastOfValue = t[soughtLength - 1] | 0x20;
            while (i > 0)
            {
                for (; i >= 4; i -= 4)
                {
                    ulong u = *(ulong*)(anchor + i - 4), x = u ^ allA, y = u ^ allB;
                    if (((((x - EachChar) & ~x) | ((y - EachChar) & ~y)) & ~LowBits) != 0) break;
                }
                int stop = Math.Max(i - 4, 0);
                while (i > stop)
                {
                    char c = anchor[--i];
                    if (c != a && c != b) continue;
                    int z = tail[i] | 0x20;
                    if ((z != lastOfValue && (z | lastOfValue) <= 0x7F) || !MatchesIgnoreCase(s + i, t, soughtLength)) continue;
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

    private static unsafe bool MatchesIgnoreCase(char* s, char* t, int length)
    {
        for (int i = 0; i < length; i++)
        {
            char c = s[i], d = t[i];
            if (c == d || ((c ^ d) == 0x20 && IsAsciiLetter(c))) continue;
            if (c <= 0x7F || d <= 0x7F) return false;
            // Halves of a pair mean nothing alone: the runtime compares the whole.
            if (char.IsSurrogate(c) || char.IsSurrogate(d)) return string.Equals(new string(s, 0, length), new string(t, 0, length), StringComparison.OrdinalIgnoreCase);
            if (!IgnoreCasePairs.AreEqual(c, d)) return false;
        }
        return true;
    }
}
#endif
