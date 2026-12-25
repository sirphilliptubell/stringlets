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

    /// <summary>For different characters, neither a surrogate.</summary>
    internal static bool AreEqual(char a, char b)
    {
        int pair = a << 16 | b, at = (a ^ b * 31) & (Size - 1);
        if (Equal[at] == pair) return true;
        if (Different[at] == pair) return false;
        bool equal = string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);
        (equal ? Equal : Different)[at] = pair;
        return equal;
    }
}
#endif
