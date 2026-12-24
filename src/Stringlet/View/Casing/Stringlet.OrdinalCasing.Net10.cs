#if NET10_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    private Stringlet ChangeCaseOrdinalShort(bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length;
        ref char s = ref MemoryMarshal.GetReference(src);
        char firstLetter = toUpper ? 'a' : 'A';
        ulong first = firstLetter * 0x0001_0001_0001_0001UL;
        ulong end = (firstLetter + 26UL) * 0x0001_0001_0001_0001UL;

        // The first character that changes or is not ASCII.
        int i = 0;
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0 || CaseBits(chars, first, end) != 0) break;
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c >= 0x80 || (uint)(c - firstLetter) < 26) break;
        }
        if (i == n) return this;

        string result = StringFactory.AllocateForFill(n, out Span<char> destination);
        ref char d = ref MemoryMarshal.GetReference(destination);
        src.Slice(0, i).CopyTo(destination);
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0) break;
            Unsafe.WriteUnaligned(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref d, i)), chars ^ CaseBits(chars, first, end));
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c >= 0x80)
            {
                OrdinalCasing.Change(src.Slice(i), destination.Slice(i), toUpper);
                break;
            }
            Unsafe.Add(ref d, i) = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
        }
        return new Stringlet(result);
    }
}
#endif
