using System;

namespace Stringlets;

/// <summary>
/// .NET 11 ordinal (simple, length-preserving) casing. On .NET 11 the runtime's own implementation is used; older targets
/// use tables generated from .NET 11 (see OrdinalCasing.Data.cs and tools/generate-ordinal-casing.cs).
/// </summary>
internal static partial class OrdinalCasing
{
    public static void Change(ReadOnlySpan<char> source, Span<char> destination, bool toUpper)
    {
#if NET11_0_OR_GREATER
        if (toUpper) source.ToUpperOrdinal(destination);
        else source.ToLowerOrdinal(destination);
#else
        ChangeWithTable(source, destination, toUpper);
#endif
    }

    /// <summary>The table-based implementation used below .NET 11; compiled everywhere so .NET 11 tests can verify it.</summary>
    internal static void ChangeWithTable(ReadOnlySpan<char> source, Span<char> destination, bool toUpper)
    {
        int i = 0;
        while (i < source.Length)
        {
            char c = source[i];
            if (c < 0x80)
            {
#if NET8_0_OR_GREATER
                // Convert the whole ASCII run at once; the call stops at the first non-ASCII character.
                ReadOnlySpan<char> run = source.Slice(i);
                Span<char> target = destination.Slice(i);
                _ = toUpper ? System.Text.Ascii.ToUpper(run, target, out int written) : System.Text.Ascii.ToLower(run, target, out written);
                i += written;
#else
                destination[i] = toUpper
                    ? (uint)(c - 'a') <= 'z' - 'a' ? (char)(c & ~0x20) : c
                    : (uint)(c - 'A') <= 'Z' - 'A' ? (char)(c | 0x20) : c;
                i++;
#endif
                continue;
            }
            if (char.IsHighSurrogate(c) && i + 1 < source.Length && char.IsLowSurrogate(source[i + 1]))
            {
                int scalar = char.ConvertToUtf32(c, source[i + 1]);
                int mapped = MapSupplementary(scalar, toUpper);
                int v = mapped - 0x10000;
                destination[i] = (char)(0xD800 + (v >> 10));
                destination[i + 1] = (char)(0xDC00 + (v & 0x3FF));
                i += 2;
            }
            else
            {
                destination[i] = TableMap(c, toUpper);
                i++;
            }
        }
    }

    /// <summary>Ordinal uppercase of a single UTF-16 code unit (surrogates map to themselves).</summary>
    public static char ToUpper(char c)
    {
        if (c < 0x80) return (uint)(c - 'a') <= 'z' - 'a' ? (char)(c & ~0x20) : c;
#if NET11_0_OR_GREATER
        return char.ToUpperOrdinal(c);
#else
        return MapBmp(c, s_upperBmpKeys, s_upperBmpValues);
#endif
    }

    /// <summary>Ordinal lowercase of a single UTF-16 code unit (surrogates map to themselves).</summary>
    public static char ToLower(char c)
    {
        if (c < 0x80) return (uint)(c - 'A') <= 'Z' - 'A' ? (char)(c | 0x20) : c;
#if NET11_0_OR_GREATER
        return char.ToLowerOrdinal(c);
#else
        return MapBmp(c, s_lowerBmpKeys, s_lowerBmpValues);
#endif
    }

    internal static char MapBmp(char c, ushort[] keys, ushort[] values)
    {
        int i = Array.BinarySearch(keys, (ushort)c);
        return i >= 0 ? (char)values[i] : c;
    }

    internal static int MapSupplementary(int scalar, bool toUpper)
    {
        int[] keys = toUpper ? s_upperSupplementaryKeys : s_lowerSupplementaryKeys;
        int i = Array.BinarySearch(keys, scalar);
        return i >= 0 ? (toUpper ? s_upperSupplementaryValues : s_lowerSupplementaryValues)[i] : scalar;
    }

    /// <summary>Table-based mapping, compiled on every target so tests on .NET 11 can compare it with the runtime.</summary>
    internal static char TableMap(char c, bool toUpper) =>
        toUpper ? MapBmp(c, s_upperBmpKeys, s_upperBmpValues) : MapBmp(c, s_lowerBmpKeys, s_lowerBmpValues);
}
