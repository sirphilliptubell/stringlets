#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// <see cref="ChangeCaseOrdinal"/> on .NET Framework: finds the first change and converts ASCII text four characters
    /// at a time from the pinned string; text from the first non-ASCII character on goes to
    /// <see cref="OrdinalCasing.Change"/>. The fields are copied to locals and checked against their own string first,
    /// so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe Stringlet ChangeCaseOrdinalFramework(bool toUpper)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (length == 0) return this;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange("this");
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL, LaneBits = 0x0080_0080_0080_0080UL;
        char lo = toUpper ? 'a' : 'A';
        ulong firstLanes = LaneBits - lo * 0x0001_0001_0001_0001UL;
        ulong endLanes = LaneBits - (lo + 26u) * 0x0001_0001_0001_0001UL;
        string result;
        int i = 0;
        fixed (char* chars = text)
        {
            char* source = chars + start;
            for (; i <= length - 4; i += 4)
            {
                ulong x = *(ulong*)(source + i);
                if ((x & HighBits) != 0 || (((x + firstLanes) ^ (x + endLanes)) & LaneBits) != 0) break;
            }
            for (; i < length; i++)
            {
                char c = source[i];
                if (c >= 0x80 || (uint)(c - lo) <= 'z' - 'a') break;
            }
            if (i == length) return this;

            result = new string('\0', length);
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)i * sizeof(char));
                for (; i <= length - 4; i += 4)
                {
                    ulong x = *(ulong*)(source + i);
                    if ((x & HighBits) != 0) break;
                    *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & LaneBits) >> 2);
                }
                for (; i < length; i++)
                {
                    char c = source[i];
                    if (c >= 0x80) break;
                    destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                }
            }
        }
        if (i < length)
        {
            Span<char> destination = System.Runtime.InteropServices.MemoryMarshal.AsMemory(result.AsMemory()).Span;
            OrdinalCasing.Change(text.AsSpan(start + i, length - i), destination.Slice(i), toUpper);
        }
        return new Stringlet(result);
    }
}
#endif
