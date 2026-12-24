#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

internal static partial class StringletHashing
{
    // The hashes over pinned strings. Each checks its range against the string it was given, so a
    // torn view throws instead of reading past it.

    /// <summary>From this many characters, pinning the string is faster than its indexer.</summary>
    private const int PinnedHash = 5;

    private const ulong Each = 0x0001_0001_0001_0001UL, NonAscii = 0xFF80 * Each, Bit7 = 0x80 * Each, Bit15 = 0x8000 * Each;

    /// <summary><see cref="Legacy64(string, int, int)"/>.</summary>
    private static unsafe int Legacy64Pinned(string text, int start, int length)
    {
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        unchecked
        {
            int hash1 = 5381, hash2 = hash1;
            fixed (char* chars = text)
            {
                char* p = chars + start, last = p + length - 1;
                int c;
                for (; p < last; p += 2)
                {
                    if ((c = p[0]) == 0) goto Done;
                    hash1 = ((hash1 << 5) + hash1) ^ c;
                    if ((c = p[1]) == 0) goto Done;
                    hash2 = ((hash2 << 5) + hash2) ^ c;
                }
                if (p == last) hash1 = *p == 0 ? hash1 : ((hash1 << 5) + hash1) ^ *p;
            Done:;
            }
            return hash1 + (hash2 * 1566083941);
        }
    }

    /// <summary><see cref="TryHashIgnoreCase"/>.</summary>
    private static unsafe bool TryHashIgnoreCasePinned(string text, int start, int length, out int hash)
    {
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        unchecked
        {
            int h = IgnoreCaseSeed, page = 0;
            char[]? upper = null; // of the page
            fixed (char* chars = text)
            {
                char* p = chars + start, end = p + length;
                while (p < end)
                {
                    ulong x;
                    if (end - p < 4 || ((x = *(ulong*)p) & NonAscii) != 0 || ((x - Each) & Bit15) != 0)
                    {
                        // The end, a '\0', or characters outside ASCII: one at a time.
                        char* stop = end - p < 4 ? end : p + 4;
                        for (; p < stop; p++)
                        {
                            char c = *p;
                            if (c == 0)
                            {
                                hash = h;
                                return true;
                            }
                            if (c > 0x7F)
                            {
                                if (c >= 0xD800 && c <= 0xDBFF && PairsHaveCase(c))
                                {
                                    hash = 0;
                                    return false;
                                }
                                if (upper is null || c >> 8 != page)
                                {
                                    page = c >> 8;
                                    upper = s_upperPages[page] ?? UpperPage(page);
                                }
                                c = upper[(byte)c];
                            }
                            else if ((uint)(c - 'a') <= 'z' - 'a')
                            {
                                c = (char)(c - 0x20);
                            }
                            h = ((h << 5) + h) ^ c;
                        }
                        continue;
                    }
                    // Upper-case the characters from a to z: those that reach bit 7 when 0x1F is added, but not when 5 is.
                    x ^= (((x + 0x1F * Each) & ~(x + 5 * Each)) & Bit7) >> 2;
                    h = ((h << 5) + h) ^ (ushort)x;
                    h = ((h << 5) + h) ^ (ushort)(x >> 16);
                    h = ((h << 5) + h) ^ (ushort)(x >> 32);
                    h = ((h << 5) + h) ^ (ushort)(x >> 48);
                    p += 4;
                }
            }
            hash = h;
            return true;
        }
    }
}
#endif
