#if NET10_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Ordinal comparison of spans with at most <see cref="ShortCompareLimit"/> common characters (little-endian).</summary>
    private static int CompareOrdinalShort(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        int common = Math.Min(a.Length, b.Length);
        ref char ra = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(a);
        ref char rb = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(b);
        int i = 0;
        // Reads stay within the first `common` characters of each span.
        for (; i <= common - 4; i += 4)
        {
            ulong x = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref ra, i)));
            ulong y = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref rb, i)));
            if (x != y)
            {
                i += System.Numerics.BitOperations.TrailingZeroCount(x ^ y) >> 4; // first differing char, little-endian
                return Unsafe.Add(ref ra, i) - Unsafe.Add(ref rb, i);
            }
        }
        for (; i < common; i++)
        {
            int d = Unsafe.Add(ref ra, i) - Unsafe.Add(ref rb, i);
            if (d != 0) return d;
        }
        return a.Length - b.Length;
    }
}
#endif
