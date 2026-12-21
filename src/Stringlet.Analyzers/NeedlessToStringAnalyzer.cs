using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Stringlets.Analyzers;

/// <summary>
/// STRINGLET002: <c>s.ToString()</c> or <c>(string)s</c> is passed where the Stringlet itself would bind without the copy:
/// an argument whose call still binds, with <c>s</c> or <c>s.AsSpan()</c> there, to a <c>Stringlet</c> or
/// <c>ReadOnlySpan&lt;char&gt;</c> parameter; or a hole of an interpolated string built by a handler that formats a
/// Stringlet without a string.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NeedlessToStringAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "STRINGLET002";

    /// <summary>Diagnostic property naming the replacement: <see cref="Bare"/> or <see cref="AsSpan"/>.</summary>
    public const string FormKey = "Form";
    public const string Bare = "Bare";
    public const string AsSpan = "AsSpan";

    internal static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Pass the Stringlet instead of a string copy",
        messageFormat: "'{0}' copies the Stringlet into a new string; '{1}' works here without the copy",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "ToString() and the string cast allocate a copy of the characters. This call has an overload, or this interpolated string has a handler, that takes the Stringlet or its span directly.",
        helpLinkUri: "https://github.com/sirphilliptubell/stringlets/blob/main/docs/analyzers.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            ImmutableArray<INamedTypeSymbol> stringlets = KnownTypes.Stringlets(start.Compilation, start.Options.AnalyzerConfigOptionsProvider.GlobalOptions);
            INamedTypeSymbol? charSpan = KnownTypes.CharSpan(start.Compilation);
            if (stringlets.IsEmpty || charSpan is null)
            {
                return;
            }

            INamedTypeSymbol? spanFormattable = start.Compilation.GetTypeByMetadataName("System.ISpanFormattable");
            start.RegisterOperationAction(ctx => AnalyzeArgument(ctx, stringlets, charSpan), OperationKind.Argument);
            start.RegisterSyntaxNodeAction(ctx => AnalyzeHole(ctx, stringlets, spanFormattable), SyntaxKind.Interpolation);
        });
    }

    private static void AnalyzeArgument(OperationAnalysisContext context, ImmutableArray<INamedTypeSymbol> stringlets, INamedTypeSymbol charSpan)
    {
        var argument = (IArgumentOperation)context.Operation;
        if (argument.ArgumentKind != ArgumentKind.Explicit
            || argument.Parameter is null
            || argument.Parameter.RefKind != RefKind.None
            || argument.Syntax is not ArgumentSyntax { RefKindKeyword.RawKind: 0 } argumentSyntax
            || argumentSyntax.Parent is not ArgumentListSyntax { Parent: ExpressionSyntax call } argumentList
            || call is not (InvocationExpressionSyntax or ObjectCreationExpressionSyntax)
            || StringletConversions.ConvertedStringlet(argument.Value, stringlets) is null
            || argument.SemanticModel is not { } model)
        {
            return;
        }

        ExpressionSyntax conversion = argumentSyntax.Expression;
        ExpressionSyntax? operand = StringletConversions.OperandSyntax(conversion);
        if (operand is null)
        {
            return;
        }

        int index = argumentList.Arguments.IndexOf(argumentSyntax);
        string? form = Binds(model, call, argumentSyntax, index, operand.WithoutTrivia(), stringlets, charSpan, allowStringlet: true) ? Bare
            : Binds(model, call, argumentSyntax, index, StringletConversions.AsSpan(operand), stringlets, charSpan, allowStringlet: false) ? AsSpan
            : null;
        if (form is not null)
        {
            Report(context.ReportDiagnostic, conversion, operand, form);
        }
    }

    /// <summary>True when <paramref name="call"/>, with the argument replaced, binds to one method whose parameter there is wanted.</summary>
    private static bool Binds(SemanticModel model, ExpressionSyntax call, ArgumentSyntax argument, int index, ExpressionSyntax replacement,
        ImmutableArray<INamedTypeSymbol> stringlets, INamedTypeSymbol charSpan, bool allowStringlet)
    {
        ExpressionSyntax speculative = call.ReplaceNode(argument, argument.WithExpression(replacement));
        if (model.GetSpeculativeSymbolInfo(call.SpanStart, speculative, SpeculativeBindingOption.BindAsExpression).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        IParameterSymbol? parameter = argument.NameColon is { } name
            ? method.Parameters.FirstOrDefault(p => p.Name == name.Name.Identifier.ValueText)
            : index < method.Parameters.Length ? method.Parameters[index] : null;
        if (parameter is null || parameter.IsParams || parameter.RefKind != RefKind.None)
        {
            return false;
        }

        return SymbolEqualityComparer.Default.Equals(parameter.Type, charSpan)
            || (allowStringlet && KnownTypes.IsStringlet(parameter.Type, stringlets));
    }

    private static void AnalyzeHole(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> stringlets, INamedTypeSymbol? spanFormattable)
    {
        var hole = (InterpolationSyntax)context.Node;
        ExpressionSyntax conversion = hole.Expression;
        ExpressionSyntax? operand = StringletConversions.OperandSyntax(conversion);
        if (operand is null
            || StringletConversions.ConvertedStringlet(context.SemanticModel.GetOperation(conversion, context.CancellationToken), stringlets) is not { } stringlet
            || hole.Parent is not InterpolatedStringExpressionSyntax interpolated
            || HandlerType(context.SemanticModel.GetOperation(interpolated, context.CancellationToken), context.SemanticModel.Compilation) is not { } handler
            || !FormatsWithoutString(handler, (INamedTypeSymbol)stringlet.Type!, stringlets, spanFormattable))
        {
            return;
        }

        Report(context.ReportDiagnostic, conversion, operand, Bare);
    }

    /// <summary>
    /// The handler that builds the interpolated string: the one it is converted to, or, for an interpolated string that
    /// is a plain <c>string</c>, the BCL's <c>DefaultInterpolatedStringHandler</c> (which the compiler uses when it exists,
    /// though the operation tree does not show it). Null for <c>FormattableString</c> and <c>IFormattable</c>.
    /// </summary>
    private static ITypeSymbol? HandlerType(IOperation? operation, Compilation compilation)
    {
        IOperation? interpolated = null;
        for (; operation is IInterpolatedStringOperation or IInterpolatedStringAdditionOperation; operation = operation.Parent)
        {
            interpolated = operation;
        }

        if (operation is IInterpolatedStringHandlerCreationOperation creation)
        {
            return creation.HandlerCreation.Type;
        }

        if (interpolated is not { Type.SpecialType: SpecialType.System_String, ConstantValue.HasValue: false }
            || operation is IConversionOperation { Type.Name: "FormattableString" or "IFormattable" })
        {
            return null;
        }

        return compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.DefaultInterpolatedStringHandler");
    }

    private static bool FormatsWithoutString(ITypeSymbol handler, INamedTypeSymbol stringlet, ImmutableArray<INamedTypeSymbol> stringlets, INamedTypeSymbol? spanFormattable)
    {
        IMethodSymbol[] appends = handler.GetMembers("AppendFormatted").OfType<IMethodSymbol>().Where(m => !m.IsStatic && m.Parameters.Length > 0).ToArray();
        if (appends.Any(m => KnownTypes.IsStringlet(m.Parameters[0].Type, stringlets)))
        {
            return true;
        }

        return spanFormattable is not null
            && stringlet.AllInterfaces.Contains(spanFormattable, SymbolEqualityComparer.Default)
            && appends.Any(m => m.IsGenericMethod && m.Parameters[0].Type is ITypeParameterSymbol);
    }

    private static void Report(System.Action<Diagnostic> report, ExpressionSyntax conversion, ExpressionSyntax operand, string form)
    {
        string replacement = form == Bare ? operand.WithoutTrivia().ToString() : StringletConversions.AsSpan(operand).ToString();
        report(Diagnostic.Create(Rule, conversion.GetLocation(), ImmutableDictionary<string, string?>.Empty.Add(FormKey, form),
            conversion.WithoutTrivia().ToString(), replacement));
    }
}
