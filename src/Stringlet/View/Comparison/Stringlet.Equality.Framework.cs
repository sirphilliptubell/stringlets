#if !NET6_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // The span path out of line, so the short-view path in Equals stays small on .NET Framework, whose JIT otherwise
    // slows the whole method down (measured: IndexOf on 8 characters, 12.8 ns inline against 7.4 ns out of line).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool SequenceEqualSpan(Stringlet value) => AsSpan().SequenceEqual(value.AsSpan());

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool SequenceEqualSpan(string value) => AsSpan().SequenceEqual(value.AsSpan());

    // Out of line, so EqualsCore has no span locals: .NET Framework clears them on every call, whichever branch runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SequenceEqualSpans(in Stringlet a, in Stringlet b) => a.AsSpan().SequenceEqual(b.AsSpan());

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryEqualsSpansIgnoreCase(in Stringlet a, in Stringlet b, out bool equal) =>
        AsciiIgnoreCase.TryEquals(a.AsSpan(), b.AsSpan(), out equal);

    // By reference on .NET Framework: copying the two 16-byte views costs about 11 ns there (on .NET 10 by reference
    // was slightly slower).
    private static bool EqualsCore(in Stringlet a, in Stringlet b, StringComparison comparisonType)
    {
        switch (comparisonType)
        {
            case StringComparison.Ordinal:
                CheckStringComparison(comparisonType);
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
                return a._length == b._length && EqualsOrdinal(a, b);
#else
                return a._length == b._length && SequenceEqualSpans(a, b);
#endif
            case StringComparison.OrdinalIgnoreCase:
                // Case folding never changes length, on any runtime; ASCII text is decided in place (AsciiIgnoreCase).
                if (a._length != b._length) return false;
#if STRINGLET_UNSAFE
                // .NET Framework: the ASCII check reads the strings themselves, four characters at a time (ADR 0004).
                if (!DictionaryHashing.RuntimeHashes)
                {
                    if (TryEqualsAsciiIgnoreCaseFramework(a, b, out bool same)) return same;
                }
                else
#endif
                if (TryEqualsSpansIgnoreCase(a, b, out bool equal)) return equal;
                // Compare the two ranges in place, without copying either to a string. (Equal lengths: equal means 0.)
                return a._length == 0 || string.Compare(a._value, a._start, b._value, b._start, a._length, StringComparison.OrdinalIgnoreCase) == 0;
            default:
                CheckStringComparison(comparisonType);
                return CompareRanges(a, b, comparisonType) == 0;
        }
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>From this many characters, ordinal equality uses vectors.</summary>
    private const int PinnedEquals = 289;

    /// <summary>
    /// Whether two ranges of the same length have the same characters, from the pinned strings eight characters at a time.
    /// Each range is checked against the string held in the parameter, so a torn view throws instead of reading past it.
    /// </summary>
    private static unsafe bool EqualsPinned(string textA, int startA, string textB, int startB, int length)
    {
        if ((uint)startA > (uint)textA.Length || (uint)length > (uint)(textA.Length - startA)
            || (uint)startB > (uint)textB.Length || (uint)length > (uint)(textB.Length - startB))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startA));
        }
        fixed (char* charsA = textA)
        fixed (char* charsB = textB)
        {
            char* x = charsA + startA, y = charsB + startB;
            if (length >= PinnedEquals) return *(ulong*)x == *(ulong*)y && EqualsPinnedSpans(x, y, length);
            for (; length >= 8; length -= 8, x += 8, y += 8)
            {
                if (*(ulong*)x != *(ulong*)y || *(ulong*)(x + 4) != *(ulong*)(y + 4)) return false;
            }
            if ((length & 4) != 0)
            {
                if (*(ulong*)x != *(ulong*)y) return false;
                x += 4;
                y += 4;
            }
            if ((length & 2) != 0)
            {
                if (*(uint*)x != *(uint*)y) return false;
                x += 2;
                y += 2;
            }
            return (length & 1) == 0 || *x == *y;
        }
    }

    // Out of line: choosing inside EqualsCore made its other cases slower.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool EqualsOrdinal(in Stringlet a, in Stringlet b) =>
        DictionaryHashing.RuntimeHashes ? SequenceEqualSpans(a, b) : EqualsPinned(a._value!, a._start, b._value!, b._start, a._length);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe bool EqualsPinnedSpans(char* x, char* y, int length) =>
        new ReadOnlySpan<char>(x, length).SequenceEqual(new ReadOnlySpan<char>(y, length));

    /// <summary>
    /// <see cref="AsciiIgnoreCase.TryEquals"/> on .NET Framework, from the pinned strings four characters at a time:
    /// decides (returns true) unless it meets a non-ASCII character before a difference. Two ASCII characters that
    /// differ ignoring case decide the comparison, whatever follows. The fields are copied to locals and checked
    /// against their own strings first, so a torn view throws instead of reading past it.
    /// </summary>
    private static unsafe bool TryEqualsAsciiIgnoreCaseFramework(in Stringlet a, in Stringlet b, out bool equal)
    {
        string? textA = a._value, textB = b._value;
        int startA = a._start, startB = b._start, length = a._length;
        if (textA is null || textB is null || length != b._length
            || (uint)startA > (uint)textA.Length || (uint)length > (uint)(textA.Length - startA)
            || (uint)startB > (uint)textB.Length || (uint)length > (uint)(textB.Length - startB))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(a));
        }
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL, LaneBits = 0x0080_0080_0080_0080UL;
        const ulong UpperFirst = LaneBits - 'A' * 0x0001_0001_0001_0001UL, UpperEnd = LaneBits - ('Z' + 1) * 0x0001_0001_0001_0001UL;
        fixed (char* charsA = textA)
        fixed (char* charsB = textB)
        {
            char* x = charsA + startA, y = charsB + startB;
            int i = 0;
            for (; i <= length - 4; i += 4)
            {
                ulong u = *(ulong*)(x + i), v = *(ulong*)(y + i);
                if (((u | v) & HighBits) != 0) goto Undecided;
                if (u != v)
                {
                    // Lower-case the upper-case letters of both and compare again.
                    u ^= (((u + UpperFirst) ^ (u + UpperEnd)) & LaneBits) >> 2;
                    v ^= (((v + UpperFirst) ^ (v + UpperEnd)) & LaneBits) >> 2;
                    if (u != v)
                    {
                        equal = false;
                        return true;
                    }
                }
            }
            for (; i < length; i++)
            {
                char c = x[i], d = y[i];
                if ((c | d) > 0x7F) goto Undecided;
                if (c != d && ((c | 0x20) != (d | 0x20) || (uint)((c | 0x20) - 'a') > 'z' - 'a'))
                {
                    equal = false;
                    return true;
                }
            }
        }
        equal = true;
        return true;
    Undecided:
        equal = false;
        return false;
    }
#endif
}
#endif
