using System;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Stringlets.Embedded;

/// <summary>MSBuild settings, as exposed by build/Stringlets.Embedded.targets through CompilerVisibleProperty.</summary>
internal sealed record EmbedOptions(string Namespace, string Accessibility, bool EmbedPolyfills, bool ImplicitUsing = true)
{
    public const string DefaultNamespace = "Stringlets";

    public bool IsInternal => string.Equals(Accessibility, "internal", StringComparison.OrdinalIgnoreCase);

    public bool IsValidAccessibility => IsInternal || string.Equals(Accessibility, "public", StringComparison.OrdinalIgnoreCase);

    public static EmbedOptions Read(AnalyzerConfigOptions options)
    {
        string ns = Get(options, "StringletEffectiveNamespace")
            ?? Get(options, "StringletNamespace")
            ?? Get(options, "RootNamespace")
            ?? DefaultNamespace;
        string accessibility = Get(options, "StringletAccessibility") ?? "internal";
        bool polyfills = !string.Equals(Get(options, "StringletEmbedPolyfills"), "false", StringComparison.OrdinalIgnoreCase);
        bool implicitUsing = !string.Equals(Get(options, "StringletImplicitUsing"), "false", StringComparison.OrdinalIgnoreCase);
        return new EmbedOptions(ns, accessibility, polyfills, implicitUsing);
    }

    private static string? Get(AnalyzerConfigOptions options, string name) =>
        options.TryGetValue("build_property." + name, out string? value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
}
