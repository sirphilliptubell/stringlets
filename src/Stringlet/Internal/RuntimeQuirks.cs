#if !NET6_0_OR_GREATER
using System;

namespace Stringlets;

/// <summary>
/// Behaviors where .NET Framework and .NET Core differ for the same <see cref="string"/> call. The netstandard2.0 build
/// probes the running runtime once so that Stringlet matches whichever runtime hosts it.
/// </summary>
internal static class RuntimeQuirks
{
    /// <summary><c>"a".Remove(1)</c> throws on .NET Framework and returns <c>"a"</c> on .NET Core.</summary>
    public static readonly bool RemoveAtLengthThrows = Throws(() => "a".Remove(1));

    private static bool Throws(Func<object> probe)
    {
        try
        {
            probe();
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }
}
#endif
