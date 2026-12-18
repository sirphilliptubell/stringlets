using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Stringlets.Analyzers;

/// <summary>
/// Inserts <c>.AsSpan()</c> on a Stringlet argument, for STRINGLET001 and for the compiler's ambiguity error CS0121
/// when the ambiguity is between an overload taking <c>ReadOnlySpan&lt;char&gt;</c> and one taking <c>object</c>
/// (for example <c>sb.Append(s)</c>, <c>writer.Write(s)</c>, <c>Console.Write(s)</c>).
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AsSpanCodeFixProvider)), Shared]
public sealed class AsSpanCodeFixProvider : CodeFixProvider
{
    public const string AmbiguousCallId = "CS0121";

    private const string Title = "Pass the Stringlet as a span (.AsSpan())";

    public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create(BoxedStringletAnalyzer.DiagnosticId, AmbiguousCallId);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        SemanticModel? model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return;
        }

        foreach (Diagnostic diagnostic in context.Diagnostics)
        {
            SyntaxNode node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
            List<ArgumentSyntax> targets = diagnostic.Id == AmbiguousCallId
                ? FindAmbiguousStringletArguments(node, model, context.Document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GlobalOptions, context.CancellationToken)
                : node.FirstAncestorOrSelf<ArgumentSyntax>() is { } argument ? new List<ArgumentSyntax> { argument } : new List<ArgumentSyntax>();
            if (targets.Count == 0)
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(Title, ct => Task.FromResult(context.Document.WithSyntaxRoot(Wrap(root, targets))), equivalenceKey: Title),
                diagnostic);
        }
    }

    private static List<ArgumentSyntax> FindAmbiguousStringletArguments(SyntaxNode node, SemanticModel model, AnalyzerConfigOptions options, CancellationToken cancellationToken)
    {
        var result = new List<ArgumentSyntax>();
        SyntaxNode? call = node.FirstAncestorOrSelf<SyntaxNode>(n => n is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax);
        ArgumentListSyntax? arguments = call switch
        {
            InvocationExpressionSyntax invocation => invocation.ArgumentList,
            BaseObjectCreationExpressionSyntax creation => creation.ArgumentList,
            _ => null,
        };
        if (call is null || arguments is null)
        {
            return result;
        }

        ImmutableArray<INamedTypeSymbol> stringlet = KnownTypes.Stringlets(model.Compilation, options);
        INamedTypeSymbol? span = model.Compilation.GetTypeByMetadataName("System.ReadOnlySpan`1");
        if (stringlet.IsEmpty || span is null)
        {
            return result;
        }

        INamedTypeSymbol charSpan = span.Construct(model.Compilation.GetSpecialType(SpecialType.System_Char));
        IMethodSymbol[] candidates = model.GetSymbolInfo(call, cancellationToken).CandidateSymbols.OfType<IMethodSymbol>().ToArray();
        for (int i = 0; i < arguments.Arguments.Count; i++)
        {
            ArgumentSyntax argument = arguments.Arguments[i];
            if (argument.NameColon is not null
                || !KnownTypes.IsStringlet(model.GetTypeInfo(argument.Expression, cancellationToken).Type, stringlet))
            {
                continue;
            }

            bool spanCandidate = candidates.Any(m => i < m.Parameters.Length && SymbolEqualityComparer.Default.Equals(m.Parameters[i].Type, charSpan));
            bool objectCandidate = candidates.Any(m => i < m.Parameters.Length && m.Parameters[i].Type.SpecialType == SpecialType.System_Object);
            if (spanCandidate && objectCandidate)
            {
                result.Add(argument);
            }
        }

        return result;
    }

    private static SyntaxNode Wrap(SyntaxNode root, IReadOnlyCollection<ArgumentSyntax> arguments) =>
        root.ReplaceNodes(arguments, (original, _) =>
        {
            ExpressionSyntax expression = original.Expression.WithoutTrivia();
            if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax
                or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax or ThisExpressionSyntax or LiteralExpressionSyntax))
            {
                expression = SyntaxFactory.ParenthesizedExpression(expression);
            }

            ExpressionSyntax asSpan = SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, expression, SyntaxFactory.IdentifierName("AsSpan")));
            return original.WithExpression(asSpan.WithTriviaFrom(original.Expression));
        });
}
