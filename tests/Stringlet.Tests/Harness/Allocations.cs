#if NET8_0_OR_GREATER
using System;

namespace Stringlets.Tests;

public static class Allocations
{
    /// <summary>Returns the bytes allocated by <paramref name="action"/> on this thread (after warm-up), averaged per call.</summary>
    public static long Measure(Action action, int iterations = 16)
    {
        for (int i = 0; i < 4; i++) action();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++) action();
        long after = GC.GetAllocatedBytesForCurrentThread();
        return (after - before) / iterations;
    }
}
#endif
