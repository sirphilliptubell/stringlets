using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Stringlets.Analyzers;

/// <summary>STRINGLET003: a format specifier on a Stringlet interpolation hole, which Stringlet ignores (as string does).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IgnoredFormatAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "STRINGLET003";

    internal static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Format specifier on a Stringlet is ignored",
        messageFormat: "The format specifier '{0}' has no effect: a Stringlet always formats as its characters",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Stringlet, like string, ignores format strings when formatting. Remove the specifier, or transform the text explicitly (for example ToUpperInvariant()).",
        helpLinkUri: "https://github.com/sirphilliptubell/stringlets/blob/main/docs/analyzers.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            ImmutableArray<INamedTypeSymbol> stringlets = KnownTypes.Stringlets(start.Compilation, start.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
            if (stringlets.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(ctx =>
            {
                var hole = (InterpolationSyntax)ctx.Node;
                if (hole.FormatClause is { } format
                    && KnownTypes.IsStringlet(ctx.SemanticModel.GetTypeInfo(hole.Expression, ctx.CancellationToken).Type, stringlets))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, format.GetLocation(), format.FormatStringToken.ValueText));
                }
            }, SyntaxKind.Interpolation);
        });
    }
}

/// <summary>STRINGLET003: removes the ignored format specifier, keeping any alignment.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(IgnoredFormatCodeFixProvider)), Shared]
public sealed class IgnoredFormatCodeFixProvider : CodeFixProvider
{
    private const string Title = "Remove the ignored format specifier";

    public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(IgnoredFormatAnalyzer.DiagnosticId);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        foreach (Diagnostic diagnostic in context.Diagnostics)
        {
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<InterpolationSyntax>() is not { FormatClause: not null } hole)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(hole, hole.WithFormatClause(null)))), equivalenceKey: Title),
                diagnostic);
        }
    }
}
