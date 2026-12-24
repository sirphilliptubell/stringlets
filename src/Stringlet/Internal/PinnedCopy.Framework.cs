#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

/// <summary>Copies between pinned strings on .NET Framework.</summary>
internal static unsafe class PinnedCopy
{
    /// <summary>Up to this many characters, the loop is faster than <c>Buffer.MemoryCopy</c>.</summary>
    private const int ShortCopy = 15;

    /// <summary>Copies <paramref name="count"/> characters. The caller has checked both ranges, which don't overlap.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Copy(char* source, char* destination, int count)
    {
        if (count > ShortCopy)
        {
            Buffer.MemoryCopy(source, destination, (long)count * sizeof(char), (long)count * sizeof(char));
            return;
        }
        int i = 0;
        for (; i <= count - 4; i += 4) *(ulong*)(destination + i) = *(ulong*)(source + i);
        for (; i < count; i++) destination[i] = source[i];
    }
}
#endif
