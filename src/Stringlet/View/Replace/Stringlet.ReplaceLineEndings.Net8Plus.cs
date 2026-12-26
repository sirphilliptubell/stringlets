#if NET8_0_OR_GREATER
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// Adds every line ending from <paramref name="from"/> on that the replacement changes to <paramref name="breaks"/>
    /// (pairs: index, length), in one vectorized pass: each candidate is taken from a comparison bitmask, so short lines
    /// cost no search call each.
    /// </summary>
    private static void CollectLineEndings(ReadOnlySpan<char> text, int from, NewlineReplacement kind, int replacementLength, ref IntBuffer breaks, ref long newLength)
    {
        int i = from, next = from; // next: the first index not inside an ending already handled (the \n of a \r\n)
        ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(text));
        if (Vector256.IsHardwareAccelerated)
        {
            for (; i <= text.Length - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                Vector256<ushort> chars = Vector256.LoadUnsafe(ref source, (nuint)i);
                // \n \f \r, NEL, and LS/PS (0x2028 and 0x2029 differ in their lowest bit only).
                Vector256<ushort> hits = Vector256.Equals(chars, Vector256.Create((ushort)'\n'))
                    | Vector256.Equals(chars, Vector256.Create((ushort)'\f'))
                    | Vector256.Equals(chars, Vector256.Create((ushort)'\r'))
                    | Vector256.Equals(chars, Vector256.Create((ushort)0x85))
                    | Vector256.Equals(chars & Vector256.Create(unchecked((ushort)~1)), Vector256.Create((ushort)0x2028));
                uint mask = hits.ExtractMostSignificantBits();
                while (mask != 0)
                {
                    AddLineEnding(text, i + BitOperations.TrailingZeroCount(mask), kind, replacementLength, ref next, ref breaks, ref newLength);
                    mask &= mask - 1;
                }
            }
        }
        // Also after the 256-bit loop, for a tail of 8 to 15 characters.
        if (Vector128.IsHardwareAccelerated)
        {
            for (; i <= text.Length - Vector128<ushort>.Count; i += Vector128<ushort>.Count)
            {
                Vector128<ushort> chars = Vector128.LoadUnsafe(ref source, (nuint)i);
                uint mask = LineEndings(chars).ExtractMostSignificantBits();
                while (mask != 0)
                {
                    AddLineEnding(text, i + BitOperations.TrailingZeroCount(mask), kind, replacementLength, ref next, ref breaks, ref newLength);
                    mask &= mask - 1;
                }
            }
        }
        for (; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '\n' or '\f' or '\r' or '\u0085' or '\u2028' or '\u2029')
            {
                AddLineEnding(text, i, kind, replacementLength, ref next, ref breaks, ref newLength);
            }
        }
    }

#if !NET10_0_OR_GREATER
    /// <summary>Up to this length, <c>ReplaceLineEndings</c> searches with <see cref="IndexOfLineEnding"/>.</summary>
    private const int ShortLine = 32;

    /// <summary>The first line ending, or -1; eight characters at a time, the last eight again where they overlap.</summary>
    private static int IndexOfLineEnding(ReadOnlySpan<char> text)
    {
        if (Vector128.IsHardwareAccelerated && text.Length >= Vector128<ushort>.Count)
        {
            ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(text));
            int last = text.Length - Vector128<ushort>.Count;
            for (int i = 0; ; i = Math.Min(i + Vector128<ushort>.Count, last))
            {
                Vector128<ushort> hits = LineEndings(Vector128.LoadUnsafe(ref source, (nuint)i));
                if (hits != Vector128<ushort>.Zero) return i + BitOperations.TrailingZeroCount(hits.ExtractMostSignificantBits());
                if (i == last) return -1;
            }
        }
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is '\n' or '\f' or '\r' or '\u0085' or '\u2028' or '\u2029') return i;
        }
        return -1;
    }
#endif

    /// <summary>\n \f \r, NEL, and LS/PS (0x2028 and 0x2029 differ in their lowest bit only).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<ushort> LineEndings(Vector128<ushort> chars) =>
        Vector128.Equals(chars, Vector128.Create((ushort)'\n'))
        | Vector128.Equals(chars, Vector128.Create((ushort)'\f'))
        | Vector128.Equals(chars, Vector128.Create((ushort)'\r'))
        | Vector128.Equals(chars, Vector128.Create((ushort)0x85))
        | Vector128.Equals(chars & Vector128.Create(unchecked((ushort)~1)), Vector128.Create((ushort)0x2028));

    /// <summary>Handles the newline character at <paramref name="index"/> for <see cref="CollectLineEndings"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddLineEnding(ReadOnlySpan<char> text, int index, NewlineReplacement kind, int replacementLength, ref int next, ref IntBuffer breaks, ref long newLength)
    {
        if (index < next) return; // the \n of a \r\n already handled
        char c = text[index];
        int stride = 1;
        if (c == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
        {
            stride = 2;
            next = index + 2;
            if (kind.IsCrLf) return;
        }
        else if (c == kind.Single)
        {
            return;
        }
        breaks.Add(index);
        breaks.Add(stride);
        newLength += replacementLength - stride;
    }
}
#endif
