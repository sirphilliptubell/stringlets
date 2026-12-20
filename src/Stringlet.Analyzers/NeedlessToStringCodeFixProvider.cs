using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stringlets.Analyzers;

/// <summary>STRINGLET002: replaces <c>s.ToString()</c> or <c>(string)s</c> with <c>s</c> or <c>s.AsSpan()</c>, as the analyzer chose.</summary>
[ExportCodeFixProvider(Microsoft.CodeAnalysis.LanguageNames.CSharp, Name = nameof(NeedlessToStringCodeFixProvider)), Shared]
public sealed class NeedlessToStringCodeFixProvider : CodeFixProvider
{
    private const string Title = "Pass the Stringlet without copying it";

    public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(NeedlessToStringAnalyzer.DiagnosticId);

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
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not ExpressionSyntax conversion
                || StringletConversions.OperandSyntax(conversion) is not { } operand)
            {
                continue;
            }

            bool asSpan = diagnostic.Properties.TryGetValue(NeedlessToStringAnalyzer.FormKey, out string? form) && form == NeedlessToStringAnalyzer.AsSpan;
            ExpressionSyntax replacement = (asSpan ? StringletConversions.AsSpan(operand) : operand.WithoutTrivia()).WithTriviaFrom(conversion);
            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(conversion, replacement))), equivalenceKey: Title),
                diagnostic);
        }
    }
}
