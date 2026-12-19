#if NET8_0_OR_GREATER
using System;

namespace Stringlets.Tests;

public static class Allocations
{
    /// <summary>
    /// Returns the bytes allocated by <paramref name="action"/> on this thread (after warm-up), averaged per call, in the
    /// round that allocated least. An action that allocates on every call allocates in every round; taking the minimum
    /// keeps one-off runtime allocations (tiering, OSR, lazy statics) that land in one round from failing a test.
    /// </summary>
    public static long Measure(Action action, int iterations = 16, int rounds = 5)
    {
        for (int i = 0; i < 4; i++) action();
        long best = long.MaxValue;
        for (int r = 0; r < rounds; r++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++) action();
            long after = GC.GetAllocatedBytesForCurrentThread();
            best = Math.Min(best, (after - before) / iterations);
        }
        return best;
    }
}
#endif
