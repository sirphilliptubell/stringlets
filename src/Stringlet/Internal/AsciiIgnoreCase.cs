#if !NET6_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

/// <summary>
/// Ordinal ignore-case comparison and search on ASCII text, for the netstandard2.0 build, which has no span API for
/// <see cref="StringComparison.OrdinalIgnoreCase"/>. Every runtime folds ASCII the same way (a-z to A-Z, nothing else),
/// so on ASCII these give the running runtime's answer by construction. Each member returns <see langword="false"/>
/// ("fall back") when it meets a character outside ASCII before reaching a result; the caller then uses the runtime's
/// own <c>string</c> method, whose tables differ between runtimes outside ASCII.
/// </summary>
/// <remarks>
/// Text is compared four characters at a time, read through refs on netstandard2.0 and .NET Framework: their JIT does not
/// remove the portable span's bounds checks, which made span-indexed loops slower than copying the text. The embedded
/// build also compiles this for netstandard2.1, which reads through spans (see the group loops).
/// </remarks>
internal static class AsciiIgnoreCase
{
    private const ulong NonAscii = 0xFF80_FF80_FF80_FF80;

    /// <summary>Folds a-z to A-Z, as every runtime's OrdinalIgnoreCase does for ASCII. Upper, not lower: ordering depends on it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Fold(uint c) => c - 'a' <= 'z' - 'a' ? c - 0x20 : c;

    /// <summary>
    /// <see cref="Fold(uint)"/> on four ASCII characters at once. For a 16-bit lane below 0x80, <c>lane + 0x1F</c> has bit
    /// 0x80 set exactly when the lane is at least 'a', and <c>lane + 0x05</c> exactly when it is at least '{'; no lane
    /// carries into the next. Lanes that are lower-case letters lose 0x20.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong FoldAscii(ulong x)
    {
        ulong lower = (x + 0x001F_001F_001F_001F) & ~(x + 0x0005_0005_0005_0005) & 0x0080_0080_0080_0080;
        return x - (lower >> 2);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsAsciiLetter(char c) => (uint)((c | 0x20) - 'a') <= 'z' - 'a';

    // The group loops: four characters at a time. On netstandard2.0 and .NET Framework they read through a ref found
    // once per call; Unsafe comes with System.Memory, which those targets reference. netstandard2.1 has no Unsafe, and
    // the runtimes it runs on (.NET Core 3 and later) optimize span indexing well.
#if NETSTANDARD2_0 || NETFRAMEWORK
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Read4(ref char start, int g) =>
        Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref start, g * 4)));

    /// <summary>The OR of the first <paramref name="groups"/> groups of <paramref name="text"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong OrGroups(ReadOnlySpan<char> text, int groups)
    {
        ref char start = ref MemoryMarshal.GetReference(text);
        ulong any = 0;
        for (int g = 0; g < groups; g++) any |= Read4(ref start, g);
        return any;
    }

    /// <summary>The first group that is not equal and ASCII in both, or <paramref name="groups"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CompareGroups(ReadOnlySpan<char> a, ReadOnlySpan<char> b, int groups)
    {
        ref char ra = ref MemoryMarshal.GetReference(a);
        ref char rb = ref MemoryMarshal.GetReference(b);
        int g = 0;
        for (; g < groups; g++)
        {
            ulong x = Read4(ref ra, g), y = Read4(ref rb, g);
            if (((x | y) & NonAscii) != 0 || (x != y && FoldAscii(x) != FoldAscii(y))) break;
        }
        return g;
    }

    /// <summary>
    /// -1 when an ASCII group differs ignoring case; otherwise the first group with a character outside ASCII, or
    /// <paramref name="groups"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int EqualsGroups(ReadOnlySpan<char> a, ReadOnlySpan<char> b, int groups)
    {
        ref char ra = ref MemoryMarshal.GetReference(a);
        ref char rb = ref MemoryMarshal.GetReference(b);
        for (int g = 0; g < groups; g++)
        {
            ulong x = Read4(ref ra, g), y = Read4(ref rb, g);
            if (((x | y) & NonAscii) != 0) return g;
            if (x != y && FoldAscii(x) != FoldAscii(y)) return -1;
        }
        return groups;
    }
#else
    private static ulong OrGroups(ReadOnlySpan<char> text, int groups)
    {
        ReadOnlySpan<ulong> wide = MemoryMarshal.Cast<char, ulong>(text);
        ulong any = 0;
        for (int g = 0; g < groups; g++) any |= wide[g];
        return any;
    }

    private static int CompareGroups(ReadOnlySpan<char> a, ReadOnlySpan<char> b, int groups)
    {
        ReadOnlySpan<ulong> wa = MemoryMarshal.Cast<char, ulong>(a), wb = MemoryMarshal.Cast<char, ulong>(b);
        int g = 0;
        for (; g < groups; g++)
        {
            ulong x = wa[g], y = wb[g];
            if (((x | y) & NonAscii) != 0 || (x != y && FoldAscii(x) != FoldAscii(y))) break;
        }
        return g;
    }

    private static int EqualsGroups(ReadOnlySpan<char> a, ReadOnlySpan<char> b, int groups)
    {
        ReadOnlySpan<ulong> wa = MemoryMarshal.Cast<char, ulong>(a), wb = MemoryMarshal.Cast<char, ulong>(b);
        for (int g = 0; g < groups; g++)
        {
            ulong x = wa[g], y = wb[g];
            if (((x | y) & NonAscii) != 0) return g;
            if (x != y && FoldAscii(x) != FoldAscii(y)) return -1;
        }
        return groups;
    }
#endif

    /// <summary>Whether every character is ASCII.</summary>
    internal static bool IsAscii(ReadOnlySpan<char> text)
    {
        int groups = text.Length / 4;
        ulong any = OrGroups(text, groups);
        for (int i = groups * 4; i < text.Length; i++) any |= text[i];
        return (any & NonAscii) == 0;
    }

    /// <summary>
    /// Compares <paramref name="a"/> and <paramref name="b"/> ignoring ASCII case, as <c>string.Compare(a, b,
    /// OrdinalIgnoreCase)</c> does. Returns <see langword="false"/> when a character outside ASCII is reached before the
    /// result is known. <paramref name="result"/> has the sign the runtime's comparison has.
    /// </summary>
    internal static bool TryCompare(ReadOnlySpan<char> a, ReadOnlySpan<char> b, out int result)
    {
        int length = Math.Min(a.Length, b.Length);
        int g = CompareGroups(a, b, length / 4);
        // One character at a time from the group that stopped the loop, which decides or falls back within it.
        for (int i = g * 4; i < length; i++)
        {
            uint ca = a[i], cb = b[i];
            if ((ca | cb) >= 0x80)
            {
                result = 0;
                return false;
            }
            if (ca != cb)
            {
                ca = Fold(ca);
                cb = Fold(cb);
                if (ca != cb)
                {
                    result = (int)ca - (int)cb;
                    return true;
                }
            }
        }
        result = a.Length - b.Length;
        return true;
    }

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/>, of equal length, are equal ignoring ASCII case. The caller
    /// handles different lengths (never equal under OrdinalIgnoreCase). Returns <see langword="false"/> when a character
    /// outside ASCII is reached before the result is known.
    /// </summary>
    internal static bool TryEquals(ReadOnlySpan<char> a, ReadOnlySpan<char> b, out bool equal)
    {
        int g = EqualsGroups(a, b, a.Length / 4);
        if (g < 0)
        {
            equal = false;
            return true;
        }
        // One character at a time from the group that stopped the loop, which decides or falls back within it.
        for (int i = g * 4; i < a.Length; i++)
        {
            uint ca = a[i], cb = b[i];
            if ((ca | cb) >= 0x80)
            {
                equal = false;
                return false;
            }
            if (ca != cb && Fold(ca) != Fold(cb))
            {
                equal = false;
                return true;
            }
        }
        equal = true;
        return true;
    }

    /// <summary>
    /// The index of the first occurrence of <paramref name="value"/> (not empty) in <paramref name="source"/>, ignoring
    /// ASCII case, or -1. Returns <see langword="false"/> unless both are entirely ASCII: a character outside ASCII
    /// anywhere in the source could fold to an ASCII letter on some runtime and move the match.
    /// </summary>
    internal static bool TryIndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value, out int index)
    {
        index = -1;
        if (!IsAscii(value) || !IsAscii(source)) return false;
        char first = value[0];
        char other = IsAsciiLetter(first) ? (char)(first ^ 0x20) : first;
        ReadOnlySpan<char> rest = value.Slice(1);
        int last = source.Length - value.Length; // the last position a match can start at
        int start = 0;
        while (start <= last)
        {
            ReadOnlySpan<char> window = source.Slice(start, last - start + 1);
            int found = first == other ? window.IndexOf(first) : window.IndexOfAny(first, other);
            if (found < 0) return true;
            int at = start + found;
            if (EqualsAscii(source.Slice(at + 1, rest.Length), rest))
            {
                index = at;
                return true;
            }
            start = at + 1;
        }
        return true;
    }

    /// <summary>
    /// The index of the last occurrence of <paramref name="value"/> (not empty) in <paramref name="source"/>, ignoring
    /// ASCII case, or -1. Returns <see langword="false"/> unless both are entirely ASCII.
    /// </summary>
    internal static bool TryLastIndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value, out int index)
    {
        index = -1;
        if (!IsAscii(value) || !IsAscii(source)) return false;
        char first = value[0];
        char other = IsAsciiLetter(first) ? (char)(first ^ 0x20) : first;
        ReadOnlySpan<char> rest = value.Slice(1);
        int end = source.Length - value.Length + 1; // match starts lie in [0, end)
        while (end > 0)
        {
            ReadOnlySpan<char> window = source.Slice(0, end);
            int at = first == other ? window.LastIndexOf(first) : window.LastIndexOfAny(first, other);
            if (at < 0) return true;
            if (EqualsAscii(source.Slice(at + 1, rest.Length), rest))
            {
                index = at;
                return true;
            }
            end = at;
        }
        return true;
    }

    /// <summary>Equality ignoring ASCII case, for text already known to be ASCII and of equal length.</summary>
    private static bool EqualsAscii(ReadOnlySpan<char> a, ReadOnlySpan<char> b) => TryEquals(a, b, out bool equal) && equal;
}
#endif
