#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

/// <summary>
/// Whether two characters outside ASCII are equal ignoring case, as .NET Framework says: it folds them by a table of Windows, which a
/// call into it reads. The answers for the pairs asked last are kept, each in one <see cref="int"/>, so they are never read half written.
/// </summary>
internal static class IgnoreCasePairs
{
    private const int Size = 256;

    private static readonly int[] Equal = new int[Size], Different = new int[Size];

    // Chinese, Japanese and Korean text, whose pairs are too many to keep.
    private static bool IsCaseless(char c) => c - 0x2E80u <= 0xA4CF - 0x2E80 || c - 0xAC00u <= 0xD7A3 - 0xAC00;

    /// <summary>For different characters, neither a surrogate.</summary>
    internal static bool AreEqual(char a, char b)
    {
        if (IsCaseless(a) && IsCaseless(b)) return false;
        int pair = a << 16 | b;
        // The top 8 bits of the product: neighbours in an alphabet have to get places of their own.
        uint at = (uint)pair * 0x9E3779B1u >> 24;
        if (Equal[at] == pair) return true;
        if (Different[at] == pair) return false;
        bool equal = string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);
        (equal ? Equal : Different)[at] = pair;
        return equal;
    }
}
#endif
