#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Globalization;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// <see cref="ToString(Casing)"/> on .NET Framework for ASCII casing, and for invariant casing when the text from
    /// <paramref name="first"/> on is ASCII (<paramref name="requireAscii"/>; returns null otherwise). Letters are
    /// flipped four at a time where four characters are ASCII. The fields are copied to locals and checked against
    /// their own string first, so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe string? CaseAsciiFramework(int first, bool upper, bool requireAscii)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)first > (uint)length) ThrowHelper.ThrowArgumentOutOfRange("this");
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL;
        fixed (char* chars = text)
        {
            char* source = chars + start;
            if (requireAscii)
            {
                int k = first;
                for (; k <= length - 8; k += 8)
                {
                    if (((*(ulong*)(source + k) | *(ulong*)(source + k + 4)) & HighBits) != 0) return null;
                }
                for (; k < length; k++)
                {
                    if (source[k] > 0x7F) return null;
                }
            }
            char lo = upper ? 'a' : 'A';
            ulong firstLanes = 0x0080_0080_0080_0080UL - lo * 0x0001_0001_0001_0001UL;
            ulong endLanes = 0x0080_0080_0080_0080UL - (lo + 26u) * 0x0001_0001_0001_0001UL;
            string result = new('\0', length);
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)first * sizeof(char));
                int i = first;
                for (; i <= length - 4; i += 4)
                {
                    ulong x = *(ulong*)(source + i);
                    if ((x & HighBits) == 0)
                    {
                        *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & 0x0080_0080_0080_0080UL) >> 2);
                    }
                    else
                    {
                        for (int j = i; j < i + 4; j++)
                        {
                            char c = source[j];
                            destination[j] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                        }
                    }
                }
                for (; i < length; i++)
                {
                    char c = source[i];
                    destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                }
            }
            return result;
        }
    }

    /// <summary>
    /// Invariant casing on .NET Framework of text that holds non-ASCII (<see cref="CaseAsciiFramework"/> returned null),
    /// from <paramref name="first"/> on: ASCII four at a time where it can, Latin-1 from
    /// <see cref="LatinInvariantCasing"/>, and the text from the first character past U+00FF on through the culture as
    /// one string. Returns null when nothing changed, or in the unexpected case that the culture changes that text's
    /// length. The fields are copied to locals and checked against their own string first.
    /// </summary>
    private unsafe string? CaseLatinInvariantFramework(int first, bool upper, CultureInfo invariant)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)first > (uint)length) ThrowHelper.ThrowArgumentOutOfRange("this");
        string result = new('\0', length);
        int i;
        fixed (char* chars = text)
        fixed (char* destination = result)
        {
            char* source = chars + start;
            Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)first * sizeof(char));
            i = CaseLatinFramework(source, destination, first, length, upper, latin: true);
        }
        if (i < length)
        {
            string piece = text.Substring(start + i, length - i);
            string rest = upper ? invariant.TextInfo.ToUpper(piece) : invariant.TextInfo.ToLower(piece);
            if (rest.Length != piece.Length) return null;
            fixed (char* restChars = rest)
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(restChars, destination + i, (long)(length - i) * sizeof(char), (long)rest.Length * sizeof(char));
            }
        }
        return string.CompareOrdinal(result, first, text, start + first, length - first) == 0 ? null : result;
    }

    /// <summary>
    /// The rest of <see cref="CaseAsciiFramework"/> from the first group holding a non-ASCII character at
    /// <paramref name="i"/>: ASCII four at a time where it can, Latin-1 from <see cref="LatinInvariantCasing"/> when
    /// <paramref name="latin"/> (else non-ASCII is copied as is). Returns where it stopped: <paramref name="length"/>,
    /// or the first character past U+00FF when <paramref name="latin"/>. The caller has checked the range.
    /// </summary>
    private static unsafe int CaseLatinFramework(char* source, char* destination, int i, int length, bool upper, bool latin)
    {
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL, LaneBits = 0x0080_0080_0080_0080UL;
        char lo = upper ? 'a' : 'A';
        ulong firstLanes = LaneBits - lo * 0x0001_0001_0001_0001UL;
        ulong endLanes = LaneBits - (lo + 26u) * 0x0001_0001_0001_0001UL;
        char[]? table = latin ? upper ? LatinInvariantCasing.Upper : LatinInvariantCasing.Lower : null;
        while (i < length)
        {
            // One character at a time through the group that stopped the lanes, or the last few characters.
            int end = Math.Min(i + 4, length);
            for (; i < end; i++)
            {
                char c = source[i];
                if (c < 0x80) destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                else if (table is null) destination[i] = c;
                else if (c <= 0xFF) destination[i] = table[c - 0x80];
                else return i;
            }
            for (; i <= length - 4; i += 4)
            {
                ulong x = *(ulong*)(source + i);
                if ((x & HighBits) != 0) break;
                *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & LaneBits) >> 2);
            }
        }
        return i;
    }
}
#endif
