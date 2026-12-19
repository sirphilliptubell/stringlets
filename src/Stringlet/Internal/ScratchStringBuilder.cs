using System;
using System.Text;

namespace Stringlets;

/// <summary>
/// A per-thread <see cref="StringBuilder"/> reused for composite formatting, so the builders format exactly as
/// <see cref="StringBuilder.AppendFormat(string, object)"/> does without allocating one each time.
/// </summary>
internal static class ScratchStringBuilder
{
    private const int MaxCachedCapacity = 4096;

    [ThreadStatic]
    private static StringBuilder? t_cached;

    /// <summary>Takes the cached builder (or a new one when it is in use, e.g. by a nested format on this thread).</summary>
    public static StringBuilder Acquire()
    {
        StringBuilder? sb = t_cached;
        if (sb is null) return new StringBuilder();
        t_cached = null;
        sb.Clear();
        return sb;
    }

    public static void Release(StringBuilder sb)
    {
        if (sb.Capacity <= MaxCachedCapacity) t_cached = sb;
    }
}
