#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// Converts <paramref name="source"/> into <paramref name="destination"/> while its characters are at most U+00FF,
    /// and returns how many it converted.
    /// </summary>
    private static int CaseLatin1Invariant(ReadOnlySpan<char> source, Span<char> destination, bool toUpper)
    {
        char[] latin = toUpper ? LatinInvariantCasing.Upper : LatinInvariantCasing.Lower;
        char firstLetter = toUpper ? 'a' : 'A';
        int k = 0;
        for (; k < source.Length; k++)
        {
            char c = source[k];
            if (c < 0x80) destination[k] = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
            else if (c <= 0xFF) destination[k] = latin[c - 0x80];
            else break;
        }
        return k;
    }

    private Stringlet ChangeCaseInvariantShort(bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length;
        ref char s = ref MemoryMarshal.GetReference(src);
        char firstLetter = toUpper ? 'a' : 'A';
        ulong first = firstLetter * 0x0001_0001_0001_0001UL;
        ulong end = (firstLetter + 26UL) * 0x0001_0001_0001_0001UL;

        // Find whether anything changes. Latin-1 characters are looked up; any later character goes to the general path.
        char[] latin = toUpper ? LatinInvariantCasing.Upper : LatinInvariantCasing.Lower;
        int i = 0;
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0) break;
            if (CaseBits(chars, first, end) != 0) goto Convert;
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c < 0x80)
            {
                if ((uint)(c - firstLetter) < 26) goto Convert;
            }
            else if (c <= 0xFF)
            {
                if (latin[c - 0x80] != c) goto Convert;
            }
            else
            {
                return ChangeCase(CultureInfo.InvariantCulture, toUpper);
            }
        }
        return this;

    Convert:
        string result = StringFactory.AllocateForFill(n, out Span<char> destination);
        ref char d = ref MemoryMarshal.GetReference(destination);
        int j = 0;
        for (; j <= n - 4; j += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, j)));
            if ((chars & AsciiLanes) != 0) break;
            Unsafe.WriteUnaligned(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref d, j)), chars ^ CaseBits(chars, first, end));
        }
        for (; j < n; j++)
        {
            char c = Unsafe.Add(ref s, j);
            if (c >= 0x80 && c <= 0xFF)
            {
                Unsafe.Add(ref d, j) = latin[c - 0x80];
                continue;
            }
            if (c > 0xFF)
            {
                // The rest, from the first non-ASCII character, by the culture, as the general path does.
                if (toUpper) src.Slice(j).ToUpper(destination.Slice(j), CultureInfo.InvariantCulture);
                else src.Slice(j).ToLower(destination.Slice(j), CultureInfo.InvariantCulture);
                break;
            }
            Unsafe.Add(ref d, j) = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
        }
        return new Stringlet(result);
    }
}
#endif
