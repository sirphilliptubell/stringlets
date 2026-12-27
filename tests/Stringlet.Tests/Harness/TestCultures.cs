using System;
using System.Globalization;

namespace Stringlets.Tests;

/// <summary>
/// The cultures the tests use. The suite also runs with DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1, where every culture behaves like the
/// invariant one and asking for a named one throws, unless DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=0.
/// </summary>
public static class TestCultures
{
    /// <summary>Whether the process was started in globalization-invariant mode, which .NET Framework doesn't have.</summary>
    public static readonly bool InvariantMode =
#if NETFRAMEWORK
        false;
#else
        Environment.GetEnvironmentVariable("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT") is { } value && (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase));
#endif

    /// <summary>The culture, or the invariant one where invariant mode has no others.</summary>
    public static CultureInfo Get(string name)
    {
        try
        {
            return CultureInfo.GetCultureInfo(name);
        }
        catch (CultureNotFoundException) when (InvariantMode)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    /// <summary>
    /// Whether string itself may order the two wrongly: in invariant mode, .NET 8 stops ignoring case at the first character outside ASCII,
    /// so "\u00E9a" comes after "\u00E9C". .NET 10 doesn't. Stringlet skips what two texts have in common first, and so is often right there.
    /// </summary>
    public static bool StringMisorders(StringComparison comparison, string? a, string? b)
    {
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
        return InvariantMode && comparison == StringComparison.OrdinalIgnoreCase && !(IsAscii(a) && IsAscii(b));

        static bool IsAscii(string? text) => text is null || System.Text.Ascii.IsValid(text);
#else
        return false;
#endif
    }

    /// <summary>A new instance of the culture, for code that treats instances of one culture differently.</summary>
    public static CultureInfo New(string name) => new(Get(name).Name);
}
