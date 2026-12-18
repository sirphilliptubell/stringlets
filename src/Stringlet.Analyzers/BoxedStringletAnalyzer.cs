using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Stringlets.Analyzers;

/// <summary>
/// STRINGLET001: a Stringlet is boxed into an <c>object</c> parameter although the same method group has an overload
/// taking <c>ReadOnlySpan&lt;char&gt;</c> at that position. The object overload typically calls <c>ToString()</c>, copying
/// the characters; passing <c>s.AsSpan()</c> binds the span overload instead.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BoxedStringletAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "STRINGLET001";

    internal static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Pass the Stringlet as a span instead of boxing it",
        messageFormat: "'{0}' is boxed to object and will be copied by ToString(); an overload taking ReadOnlySpan<char> exists, so pass '.AsSpan()'",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Passing a Stringlet to an object parameter boxes it, and the callee usually calls ToString(), which allocates a copy of the characters. Call AsSpan() to use the span overload.",
        helpLinkUri: "https://github.com/sirphilliptubell/stringlet#analyzer");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            INamedTypeSymbol? stringlet = start.Compilation.GetTypeByMetadataName(KnownTypes.Stringlet);
            INamedTypeSymbol? span = start.Compilation.GetTypeByMetadataName("System.ReadOnlySpan`1");
            if (stringlet is null || span is null)
            {
                return;
            }

            INamedTypeSymbol charSpan = span.Construct(start.Compilation.GetSpecialType(SpecialType.System_Char));
            start.RegisterOperationAction(ctx => AnalyzeArgument(ctx, stringlet, charSpan), OperationKind.Argument);
        });
    }

    private static void AnalyzeArgument(OperationAnalysisContext context, INamedTypeSymbol stringlet, INamedTypeSymbol charSpan)
    {
        var argument = (IArgumentOperation)context.Operation;
        if (argument.ArgumentKind != ArgumentKind.Explicit
            || argument.Parameter is not { Type.SpecialType: SpecialType.System_Object } parameter
            || argument.Value is not IConversionOperation { IsImplicit: true } conversion
            || !SymbolEqualityComparer.Default.Equals(conversion.Operand.Type, stringlet))
        {
            return;
        }

        IMethodSymbol? method = argument.Parent switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            IObjectCreationOperation creation => creation.Constructor,
            _ => null,
        };
        if (method is null || !SpanOverloads.HasSpanSibling(method, parameter.Ordinal, charSpan))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, argument.Syntax.GetLocation(), conversion.Operand.Syntax.ToString()));
    }
}

internal static class KnownTypes
{
    public const string Stringlet = "Stringlets.Stringlet";
}

internal static class SpanOverloads
{
    /// <summary>True when the method group has an overload identical except for <c>ReadOnlySpan&lt;char&gt;</c> at <paramref name="ordinal"/> (plus optional trailing parameters).</summary>
    public static bool HasSpanSibling(IMethodSymbol method, int ordinal, INamedTypeSymbol charSpan)
    {
        IMethodSymbol original = method.ReducedFrom ?? method;
        foreach (ISymbol member in original.ContainingType.GetMembers(original.Name))
        {
            if (member is IMethodSymbol candidate
                && !SymbolEqualityComparer.Default.Equals(candidate, original)
                && candidate.IsStatic == original.IsStatic
                && candidate.Parameters.Length >= original.Parameters.Length
                && Matches(candidate, original, ordinal, charSpan))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Matches(IMethodSymbol candidate, IMethodSymbol original, int ordinal, INamedTypeSymbol charSpan)
    {
        for (int i = original.Parameters.Length; i < candidate.Parameters.Length; i++)
        {
            // Extra parameters are fine when optional: C# prefers the overload without omitted optionals, which is how
            // a Stringlet ends up silently boxed even though a span overload exists.
            if (!candidate.Parameters[i].IsOptional && !candidate.Parameters[i].IsParams)
            {
                return false;
            }
        }

        for (int i = 0; i < original.Parameters.Length; i++)
        {
            ITypeSymbol expected = i == ordinal ? charSpan : original.Parameters[i].Type;
            if (!SymbolEqualityComparer.Default.Equals(candidate.Parameters[i].Type, expected))
            {
                return false;
            }
        }

        return true;
    }
}
