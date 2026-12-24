#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // Out of line, so Compare has no span locals: .NET Framework clears them on every call, whichever branch runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int CompareSpans(in Stringlet a, in Stringlet b) => CompareOrdinalCore(a.AsSpan(), b.AsSpan());

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryCompareSpansIgnoreCase(in Stringlet a, in Stringlet b, out int result) =>
        AsciiIgnoreCase.TryCompare(a.AsSpan(), b.AsSpan(), out result);

    /// <summary>From this many characters in common, ordinal comparison uses vectors.</summary>
    private const int PinnedCompare = 257;

    /// <summary>
    /// The ordinal comparison on .NET Framework, from the pinned strings four characters at a time. Each range is checked
    /// against the string held in the parameter, so a torn view throws instead of reading past it.
    /// </summary>
    private static unsafe int CompareOrdinalFramework(string textA, int startA, int lengthA, string textB, int startB, int lengthB)
    {
        if ((uint)startA > (uint)textA.Length || (uint)lengthA > (uint)(textA.Length - startA)
            || (uint)startB > (uint)textB.Length || (uint)lengthB > (uint)(textB.Length - startB))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startA));
        }
        int length = lengthA < lengthB ? lengthA : lengthB, i = 0;
        if (length == 0) return lengthA - lengthB;
        fixed (char* charsA = textA)
        fixed (char* charsB = textB)
        {
            char* x = charsA + startA, y = charsB + startB;
            if (length >= PinnedCompare && *(ulong*)x == *(ulong*)y) return ComparePinnedSpans(x, lengthA, y, lengthB);
            while (length - i >= 8 && *(ulong*)(x + i) == *(ulong*)(y + i) && *(ulong*)(x + i + 4) == *(ulong*)(y + i + 4)) i += 8;
            if (length - i >= 4 && *(ulong*)(x + i) == *(ulong*)(y + i)) i += 4;
            for (; i < length; i++)
            {
                if (x[i] != y[i]) return x[i] - y[i];
            }
        }
        return lengthA - lengthB;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int ComparePinnedSpans(char* x, int lengthA, char* y, int lengthB) =>
        new ReadOnlySpan<char>(x, lengthA).SequenceCompareTo(new ReadOnlySpan<char>(y, lengthB));

    /// <summary>
    /// <see cref="AsciiIgnoreCase.TryCompare"/> on .NET Framework, from the pinned strings four characters at a time: decides
    /// (returns true) unless it meets a non-ASCII character before a difference. Each range is checked against the string
    /// held in the parameter, so a torn view throws instead of reading past it.
    /// </summary>
    private static unsafe bool TryCompareAsciiIgnoreCaseFramework(string textA, int startA, int lengthA, string textB, int startB, int lengthB, out int result)
    {
        if ((uint)startA > (uint)textA.Length || (uint)lengthA > (uint)(textA.Length - startA)
            || (uint)startB > (uint)textB.Length || (uint)lengthB > (uint)(textB.Length - startB))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startA));
        }
        const ulong NonAscii = 0xFF80_FF80_FF80_FF80UL, Each = 0x0001_0001_0001_0001UL;
        int length = lengthA < lengthB ? lengthA : lengthB, i = 0;
        fixed (char* charsA = textA)
        fixed (char* charsB = textB)
        {
            char* x = charsA + startA, y = charsB + startB;
            for (; length - i >= 4; i += 4)
            {
                ulong u = *(ulong*)(x + i), v = *(ulong*)(y + i);
                if (((u | v) & NonAscii) != 0) break;
                if (u == v) continue;
                // Upper-case the lower-case letters of both (as AsciiIgnoreCase does) and compare again.
                u -= ((u + 0x1F * Each) & ~(u + 0x05 * Each) & (0x80 * Each)) >> 2;
                v -= ((v + 0x1F * Each) & ~(v + 0x05 * Each) & (0x80 * Each)) >> 2;
                if (u != v) break;
            }
            // One character at a time from the group that stopped the loop, which decides or gives up within it.
            for (; i < length; i++)
            {
                uint c = x[i], d = y[i];
                if ((c | d) >= 0x80)
                {
                    result = 0;
                    return false;
                }
                if (c == d) continue;
                if (c - 'a' <= 'z' - 'a') c -= 0x20;
                if (d - 'a' <= 'z' - 'a') d -= 0x20;
                if (c != d)
                {
                    result = (int)c - (int)d;
                    return true;
                }
            }
        }
        result = lengthA - lengthB;
        return true;
    }
}
#endif
