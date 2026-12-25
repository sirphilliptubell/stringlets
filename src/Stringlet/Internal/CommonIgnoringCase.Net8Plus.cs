#if NET8_0_OR_GREATER
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Stringlets;

/// <summary>
/// The part two texts start with in common, ignoring the case of ASCII letters, read in vectors. The comparisons skip it and leave the
/// rest to the runtime, which knows how other characters are cased.
/// </summary>
internal static class CommonIgnoringCase
{
    /// <summary>The shortest text it reads.</summary>
    internal const int MinLength = 8;

    /// <summary>
    /// How many characters the texts start with that are equal, or the same ASCII letter in different cases, but never ending between
    /// the halves of a pair. 0 for text shorter than <see cref="MinLength"/>.
    /// </summary>
    internal static int Length(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        int length = Math.Min(a.Length, b.Length);
        if (length < MinLength || !Vector128.IsHardwareAccelerated) return 0;
        // Every read is of 8 or 16 characters that start at most that far before the end of the shorter span.
        ref ushort x = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(a)), y = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(b));
        int i = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            for (; i <= length - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                Vector256<ushort> different = Different(Vector256.LoadUnsafe(ref x, (nuint)i), Vector256.LoadUnsafe(ref y, (nuint)i));
                if (different != Vector256<ushort>.Zero) return Whole(a, i + First(Vector256.Equals(different, Vector256<ushort>.Zero).ExtractMostSignificantBits()));
            }
        }
        for (; i <= length - Vector128<ushort>.Count; i += Vector128<ushort>.Count)
        {
            Vector128<ushort> different = Different(Vector128.LoadUnsafe(ref x, (nuint)i), Vector128.LoadUnsafe(ref y, (nuint)i));
            if (different != Vector128<ushort>.Zero) return Whole(a, i + First(Vector128.Equals(different, Vector128<ushort>.Zero).ExtractMostSignificantBits()));
        }
        if (i < length)
        {
            // The last eight, some of them for the second time.
            i = length - Vector128<ushort>.Count;
            Vector128<ushort> different = Different(Vector128.LoadUnsafe(ref x, (nuint)i), Vector128.LoadUnsafe(ref y, (nuint)i));
            if (different != Vector128<ushort>.Zero) return Whole(a, i + First(Vector128.Equals(different, Vector128<ushort>.Zero).ExtractMostSignificantBits()));
        }
        return length;
    }

    private static int Whole(ReadOnlySpan<char> text, int length) => length > 0 && char.IsHighSurrogate(text[length - 1]) ? length - 1 : length;

    /// <summary>The first character that isn't among the equal ones, which have a bit each.</summary>
    private static int First(uint equal) => BitOperations.TrailingZeroCount(~equal);

    // Not 0 for each character that differs, unless the first is an ASCII letter and the difference its case.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<ushort> Different(Vector128<ushort> a, Vector128<ushort> b)
    {
        Vector128<ushort> bit = Vector128.Create((ushort)0x20);
        Vector128<ushort> letters = Vector128.LessThan((a | bit) - Vector128.Create((ushort)'a'), Vector128.Create((ushort)26));
        return Vector128.AndNot(a ^ b, letters & bit);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<ushort> Different(Vector256<ushort> a, Vector256<ushort> b)
    {
        Vector256<ushort> bit = Vector256.Create((ushort)0x20);
        Vector256<ushort> letters = Vector256.LessThan((a | bit) - Vector256.Create((ushort)'a'), Vector256.Create((ushort)26));
        return Vector256.AndNot(a ^ b, letters & bit);
    }
}
#endif
