using Microsoft.CodeAnalysis;

namespace Stringlets.Embedded;

internal static class EmbedDiagnostics
{
    private const string Category = "Stringlets.Embedded";

    /// <summary>Lowest C# version the embedded source compiles with (it uses <c>params ReadOnlySpan&lt;T&gt;</c>).</summary>
    public const int MinimumLanguageVersion = 13;

    public static readonly DiagnosticDescriptor InvalidAccessibility = new(
        "STRINGLET100",
        "Invalid StringletAccessibility",
        "StringletAccessibility is '{0}'; allowed values are 'internal' and 'public'",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidNamespace = new(
        "STRINGLET101",
        "Invalid StringletNamespace",
        "StringletNamespace '{0}' is not a valid C# namespace",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor LanguageVersionTooLow = new(
        "STRINGLET102",
        "C# language version too old for embedded Stringlet",
        "Embedded Stringlet needs C# {0} or later, but this project uses C# {1}. Set <LangVersion>{0}</LangVersion> (or 'latest') in the project file.",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor RequiredPackageMissing = new(
        "STRINGLET103",
        "Required package reference missing",
        "Embedded Stringlet needs {0}, which this target does not include. Add <PackageReference Include=\"{1}\" /> to this project so your own package depends on it.",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
