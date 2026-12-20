using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Stringlets.Analyzers;

internal static class KnownTypes
{
    public const string Stringlet = "Stringlets.Stringlet";

    /// <summary>
    /// The Stringlet types in scope: the package's <c>Stringlets.Stringlet</c>, plus the copy Stringlets.Embedded
    /// compiled into this project under the namespace its MSBuild targets expose.
    /// </summary>
    public static ImmutableArray<INamedTypeSymbol> Stringlets(Compilation compilation, AnalyzerConfigOptions globalOptions)
    {
        var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        Add(Stringlet);
        if (globalOptions.TryGetValue("build_property.StringletEffectiveNamespace", out string? ns) && !string.IsNullOrWhiteSpace(ns))
        {
            Add(ns.Trim() + ".Stringlet");
        }

        return builder.ToImmutable();

        void Add(string metadataName)
        {
            foreach (INamedTypeSymbol type in compilation.GetTypesByMetadataName(metadataName))
            {
                if (compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) && !builder.Contains(type, SymbolEqualityComparer.Default))
                {
                    builder.Add(type);
                }
            }
        }
    }

    public static bool IsStringlet(ITypeSymbol? type, ImmutableArray<INamedTypeSymbol> stringlets) =>
        type is not null && stringlets.Contains((type as INamedTypeSymbol)!, SymbolEqualityComparer.Default);

    /// <summary><c>ReadOnlySpan&lt;char&gt;</c>, or null when the compilation has no span type.</summary>
    public static INamedTypeSymbol? CharSpan(Compilation compilation) =>
        compilation.GetTypeByMetadataName("System.ReadOnlySpan`1")?.Construct(compilation.GetSpecialType(SpecialType.System_Char));
}

/// <summary>Recognises code that turns a Stringlet into a string: <c>s.ToString()</c> and <c>(string)s</c>.</summary>
internal static class StringletConversions
{
    /// <summary>
    /// The Stringlet operand when <paramref name="operation"/> (ignoring implicit conversions around it) is the
    /// parameterless <c>ToString()</c> on a Stringlet or the explicit Stringlet-to-string conversion; otherwise null.
    /// </summary>
    public static IOperation? ConvertedStringlet(IOperation? operation, ImmutableArray<INamedTypeSymbol> stringlets)
    {
        while (operation is IConversionOperation { IsImplicit: true } implicitConversion)
        {
            operation = implicitConversion.Operand;
        }

        switch (operation)
        {
            case IInvocationOperation { TargetMethod: { Name: "ToString", IsStatic: false, Parameters.Length: 0 }, Instance: { IsImplicit: false } instance }
                when KnownTypes.IsStringlet(instance.Type, stringlets):
                return instance;
            case IConversionOperation { IsImplicit: false, Type.SpecialType: SpecialType.System_String, OperatorMethod: not null } conversion
                when KnownTypes.IsStringlet(conversion.Operand.Type, stringlets):
                return conversion.Operand;
            default:
                return null;
        }
    }

    /// <summary>The Stringlet expression inside a <c>s.ToString()</c> or <c>(string)s</c> syntax node, or null.</summary>
    public static ExpressionSyntax? OperandSyntax(ExpressionSyntax conversion) => conversion switch
    {
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToString" } access, ArgumentList.Arguments.Count: 0 } => access.Expression,
        CastExpressionSyntax cast => cast.Expression,
        ParenthesizedExpressionSyntax parenthesized => OperandSyntax(parenthesized.Expression),
        _ => null,
    };

    /// <summary><c>expression.AsSpan()</c>, parenthesising the expression unless it is already a primary expression.</summary>
    public static ExpressionSyntax AsSpan(ExpressionSyntax expression)
    {
        expression = expression.WithoutTrivia();
        if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax
            or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax or ThisExpressionSyntax or LiteralExpressionSyntax))
        {
            expression = SyntaxFactory.ParenthesizedExpression(expression);
        }

        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, expression, SyntaxFactory.IdentifierName("AsSpan")));
    }
}
