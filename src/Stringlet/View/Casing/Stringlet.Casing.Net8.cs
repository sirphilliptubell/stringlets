#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // Up to this length, casing on .NET 8 checks and converts ASCII text four characters at a time in one inline loop,
    // instead of a search call, string.Create's state and the Ascii conversion's entry. In longer text ChangeCase wins, first for
    // ASCII text that changes.
    private const int ShortCasing = 44;

    private Stringlet ChangeCaseShort(CultureCasing tables, bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length;
        ref char s = ref MemoryMarshal.GetReference(src);
        char firstLetter = toUpper ? 'a' : 'A';
        ulong first = firstLetter * 0x0001_0001_0001_0001UL;
        ulong end = (firstLetter + 26UL) * 0x0001_0001_0001_0001UL;

        // Find whether anything changes. Latin-1 characters are looked up; for any later one, the tables do.
        int i = 0;
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0) break;
            if (CaseBits(chars, first, end) != 0) goto Convert;
        }
        if (i < n)
        {
            char[] latin = tables.Latin(toUpper);
            for (; i < n; i++)
            {
                char c = Unsafe.Add(ref s, i);
                if (c >= latin.Length) return ChangeCase(tables.Culture, toUpper);
                if (latin[c] != c) goto Convert;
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
        if (j < n)
        {
            char[] latin = tables.Latin(toUpper);
            for (; j < n; j++)
            {
                char c = Unsafe.Add(ref s, j);
                if (c >= latin.Length)
                {
                    tables.Convert(src.Slice(j), destination.Slice(j), toUpper);
                    break;
                }
                Unsafe.Add(ref d, j) = latin[c];
            }
        }
        return new Stringlet(result);
    }
}
#endif
