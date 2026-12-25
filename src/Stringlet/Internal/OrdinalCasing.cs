using System;
#if NET8_0_OR_GREATER
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
#endif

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
        int i = 0, page = -1;
        char[] pageMap = [];
        char firstLetter = toUpper ? 'a' : 'A';
        while (i < source.Length)
        {
            char c = source[i];
            if (c < 0x80)
            {
#if NET8_0_OR_GREATER
                i += ChangeAsciiBlocks(source.Slice(i), destination.Slice(i), toUpper);
#endif
                for (; i < source.Length && (c = source[i]) < 0x80; i++) destination[i] = (uint)(c - firstLetter) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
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
                continue;
            }
            if (c >> 8 != page)
            {
                page = c >> 8;
                pageMap = Pages.Get(page, toUpper);
            }
            destination[i++] = pageMap[(byte)c];
        }
    }

#if NET8_0_OR_GREATER
    /// <summary>
    /// Converts <paramref name="source"/> eight characters at a time while all eight are ASCII, and returns how many it converted.
    /// The runtime's own conversion, which takes longer to start, does the rest of a long run.
    /// </summary>
    internal static int ChangeAsciiBlocks(ReadOnlySpan<char> source, Span<char> destination, bool toUpper)
    {
        const int RuntimeAfter = 16, RuntimeRest = 48;
        int i = 0;
        for (; i <= source.Length - Vector128<ushort>.Count; i += Vector128<ushort>.Count)
        {
            if (i == RuntimeAfter && source.Length - i >= RuntimeRest)
            {
                ReadOnlySpan<char> run = source.Slice(i);
                Span<char> target = destination.Slice(i);
                _ = toUpper ? System.Text.Ascii.ToUpper(run, target, out int written) : System.Text.Ascii.ToLower(run, target, out written);
                return i + written;
            }
            Vector128<ushort> chars = Vector128.Create(MemoryMarshal.Cast<char, ushort>(source.Slice(i, Vector128<ushort>.Count)));
            if ((chars & Vector128.Create((ushort)0xFF80)) != Vector128<ushort>.Zero) break;
            Vector128<ushort> letters = Vector128.LessThan(chars - Vector128.Create(toUpper ? 'a' : (ushort)'A'), Vector128.Create((ushort)26));
            (chars ^ (letters & Vector128.Create((ushort)0x20))).CopyTo(MemoryMarshal.Cast<char, ushort>(destination.Slice(i, Vector128<ushort>.Count)));
        }
        return i;
    }
#endif

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary><see cref="ChangeWithTable"/> between pinned strings that both hold <paramref name="length"/> characters from the pointers on.</summary>
    internal static unsafe void ChangePinned(char* source, char* destination, int length, bool toUpper)
    {
        char firstLetter = toUpper ? 'a' : 'A';
        int page = -1;
        char[] pageMap = [];
        for (int i = 0; i < length; i++)
        {
            char c = source[i];
            if (c < 0x80)
            {
                destination[i] = (uint)(c - firstLetter) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                continue;
            }
            if (char.IsHighSurrogate(c) && i + 1 < length && char.IsLowSurrogate(source[i + 1]))
            {
                int v = MapSupplementary(char.ConvertToUtf32(c, source[i + 1]), toUpper) - 0x10000;
                destination[i] = (char)(0xD800 + (v >> 10));
                destination[++i] = (char)(0xDC00 + (v & 0x3FF));
                continue;
            }
            if (c >> 8 != page)
            {
                page = c >> 8;
                pageMap = Pages.Get(page, toUpper);
            }
            destination[i] = pageMap[(byte)c];
        }
    }
#endif

    /// <summary>Ordinal uppercase of a single UTF-16 code unit (surrogates map to themselves).</summary>
    public static char ToUpper(char c)
    {
        if (c < 0x80) return (uint)(c - 'a') <= 'z' - 'a' ? (char)(c & ~0x20) : c;
#if NET11_0_OR_GREATER
        return char.ToUpperOrdinal(c);
#else
        return TableMap(c, toUpper: true);
#endif
    }

    /// <summary>Ordinal lowercase of a single UTF-16 code unit (surrogates map to themselves).</summary>
    public static char ToLower(char c)
    {
        if (c < 0x80) return (uint)(c - 'A') <= 'Z' - 'A' ? (char)(c | 0x20) : c;
#if NET11_0_OR_GREATER
        return char.ToLowerOrdinal(c);
#else
        return TableMap(c, toUpper: false);
#endif
    }

    internal static int MapSupplementary(int scalar, bool toUpper)
    {
        int[] keys = toUpper ? s_upperSupplementaryKeys : s_lowerSupplementaryKeys;
        int i = Array.BinarySearch(keys, scalar);
        return i >= 0 ? (toUpper ? s_upperSupplementaryValues : s_lowerSupplementaryValues)[i] : scalar;
    }

    /// <summary>Table-based mapping, compiled on every target so tests on .NET 11 can compare it with the runtime.</summary>
    internal static char TableMap(char c, bool toUpper) =>
        Pages.Get(c >> 8, toUpper)[(byte)c];

    /// <summary>
    /// The mappings of the 256 characters that share a high byte, as an array of all 256, made when text first has one of them:
    /// a search of the keys for each character took longer than the runtime takes to case a text.
    /// </summary>
    private static class Pages
    {
        private static readonly char[]?[] s_upper = new char[]?[256];
        private static readonly char[]?[] s_lower = new char[]?[256];

        internal static char[] Get(int page, bool toUpper) => (toUpper ? s_upper : s_lower)[page] ?? Create(page, toUpper);

        private static char[] Create(int page, bool toUpper)
        {
            ushort[] keys = toUpper ? s_upperBmpKeys : s_lowerBmpKeys, values = toUpper ? s_upperBmpValues : s_lowerBmpValues;
            var map = new char[256];
            for (int i = 0; i < map.Length; i++) map[i] = (char)((page << 8) | i);
            int first = Array.BinarySearch(keys, (ushort)(page << 8));
            for (int k = first < 0 ? ~first : first; k < keys.Length && keys[k] >> 8 == page; k++) map[(byte)keys[k]] = (char)values[k];
            (toUpper ? s_upper : s_lower)[page] = map; // two threads may both make it, with the same content
            return map;
        }
    }
}
