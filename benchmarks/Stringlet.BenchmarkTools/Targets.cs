using System;
using System.Collections.Generic;
using System.Linq;

namespace Stringlets.BenchmarkTools;

/// <summary>The target frameworks the reference measures (spec: "Targets measured"), with their preprocessor symbols.</summary>
internal static class Targets
{
    public static readonly string[] All = ["net48", "net8.0", "net10.0"];

    /// <summary>
    /// The symbols the measured library build is compiled with for a target: net48 runs the netstandard2.0 build, and the
    /// package always allows unsafe code (ADR 0004).
    /// </summary>
    public static IReadOnlyList<string> LibrarySymbols(string target) =>
        [.. Symbols(target == "net48" ? "netstandard2.0" : target), "STRINGLET_UNSAFE"];

    /// <summary>The symbols the SDK defines for a target, as far as the benchmarks and library use them.</summary>
    public static IReadOnlyList<string> Symbols(string target) => target switch
    {
        "net48" => ["NETFRAMEWORK", "NET48", "NET48_OR_GREATER", "NET472_OR_GREATER", "NET462_OR_GREATER"],
        "netstandard2.0" => ["NETSTANDARD", "NETSTANDARD2_0", "NETSTANDARD2_0_OR_GREATER"],
        _ when target.StartsWith("net", StringComparison.Ordinal) && char.IsDigit(target[3]) => CoreSymbols(int.Parse(target.Substring(3).Split('.')[0], System.Globalization.CultureInfo.InvariantCulture)),
        _ => throw new ArgumentException("Unknown target " + target, nameof(target)),
    };

    private static List<string> CoreSymbols(int major)
    {
        var symbols = new List<string> { "NET", "NETCOREAPP", "NETCOREAPP3_0_OR_GREATER", "NETCOREAPP3_1_OR_GREATER", $"NET{major}_0" };
        symbols.AddRange(Enumerable.Range(5, major - 4).Select(v => $"NET{v}_0_OR_GREATER"));
        return symbols;
    }

    public static IReadOnlyList<string> Parse(string? list) =>
        list is null ? All : list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => All.Contains(t) ? t : throw new ArgumentException($"Unknown target '{t}'; use {string.Join(", ", All)}.")).ToArray();
}
