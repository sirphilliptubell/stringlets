using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stringlets.Embedded;

/// <summary>
/// Moves the library source into the consumer's namespace, makes its top-level public types internal when asked,
/// and drops polyfill types the consumer already has.
/// </summary>
internal sealed class EmbeddingRewriter : CSharpSyntaxRewriter
{
    private readonly string _namespace;
    private readonly bool _makeInternal;
    private readonly ISet<string> _skipTypes;

    public EmbeddingRewriter(string targetNamespace, bool makeInternal, ISet<string> skipTypes)
    {
        _namespace = targetNamespace;
        _makeInternal = makeInternal;
        _skipTypes = skipTypes;
    }

    public override SyntaxNode? VisitFileScopedNamespaceDeclaration(FileScopedNamespaceDeclarationSyntax node)
    {
        string original = node.Name.ToString();
        var visited = (FileScopedNamespaceDeclarationSyntax)base.VisitFileScopedNamespaceDeclaration(node)!;
        visited = visited.WithMembers(RewriteMembers(visited.Members, original));
        return original == EmbedOptions.DefaultNamespace ? visited.WithName(Rename(visited.Name)) : visited;
    }

    public override SyntaxNode? VisitNamespaceDeclaration(NamespaceDeclarationSyntax node)
    {
        string original = node.Name.ToString();
        var visited = (NamespaceDeclarationSyntax)base.VisitNamespaceDeclaration(node)!;
        visited = visited.WithMembers(RewriteMembers(visited.Members, original));
        return original == EmbedOptions.DefaultNamespace ? visited.WithName(Rename(visited.Name)) : visited;
    }

    /// <summary>Rewrites <c>Stringlets.X</c> qualified names (outside namespace declarations) to the target namespace.</summary>
    public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
    {
        if (node.Left is IdentifierNameSyntax { Identifier.ValueText: EmbedOptions.DefaultNamespace } left
            && node.Parent is not BaseNamespaceDeclarationSyntax)
        {
            return node.WithLeft(Rename(left)).WithRight((SimpleNameSyntax)Visit(node.Right)!);
        }

        return base.VisitQualifiedName(node);
    }

    private NameSyntax Rename(NameSyntax name) => SyntaxFactory.ParseName(_namespace).WithTriviaFrom(name);

    private SyntaxList<MemberDeclarationSyntax> RewriteMembers(SyntaxList<MemberDeclarationSyntax> members, string namespaceName)
    {
        var result = new List<MemberDeclarationSyntax>(members.Count);
        foreach (MemberDeclarationSyntax member in members)
        {
            if (member is BaseTypeDeclarationSyntax type && _skipTypes.Contains(namespaceName + "." + type.Identifier.ValueText))
            {
                continue;
            }

            result.Add(_makeInternal ? MakeInternal(member) : member);
        }

        return SyntaxFactory.List(result);
    }

    private static MemberDeclarationSyntax MakeInternal(MemberDeclarationSyntax member)
    {
        SyntaxTokenList modifiers = member.Modifiers;
        for (int i = 0; i < modifiers.Count; i++)
        {
            if (modifiers[i].IsKind(SyntaxKind.PublicKeyword))
            {
                SyntaxToken replacement = SyntaxFactory.Token(modifiers[i].LeadingTrivia, SyntaxKind.InternalKeyword, modifiers[i].TrailingTrivia);
                return member.WithModifiers(modifiers.Replace(modifiers[i], replacement));
            }
        }

        return member;
    }
}
