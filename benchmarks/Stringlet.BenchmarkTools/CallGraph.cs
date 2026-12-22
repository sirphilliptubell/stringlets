using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stringlets.BenchmarkTools;

/// <summary>A declared member of the library: a method, constructor, operator, property, indexer, event or field.</summary>
internal sealed record GraphMember(string Id, string TypeId, string Name, bool IsPublicApi, string File, int StartLine, int EndLine);

/// <summary>
/// Which library members reach which (design D8): built with Roslyn from <c>src/Stringlet</c> once per preprocessor-symbol
/// set (netstandard2.0, net8.0, net10.0), the measured builds, and merged. Members are keyed by documentation ID.
/// </summary>
internal sealed class CallGraph
{
    private readonly Dictionary<string, HashSet<string>> _callers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GraphMember> _members = new(StringComparer.Ordinal);
    // file (relative, '/') -> per symbol set: member spans (start line, end line, full-span start line, id) and type spans
    private readonly Dictionary<string, List<FileLayout>> _layouts = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] SymbolSets = ["netstandard2.0", "net8.0", "net10.0"];

    private sealed record FileLayout(List<(int Start, int End, int FullStart, string Id)> Members, List<(int Start, int End, string TypeId)> Types, string[] Lines);

    public IReadOnlyDictionary<string, GraphMember> Members => _members;

    /// <summary>Builds the graph from every <c>.cs</c> file under <paramref name="sourceFolder"/> (bin and obj excluded).</summary>
    public static CallGraph Build(string sourceFolder)
    {
        string[] files = Directory.EnumerateFiles(sourceFolder, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .Order(StringComparer.Ordinal).ToArray();
        return Build(sourceFolder, files.Select(f => (Path.GetRelativePath(sourceFolder, f).Replace('\\', '/'), File.ReadAllText(f))));
    }

    public static CallGraph Build(string sourceFolder, IEnumerable<(string RelativePath, string Text)> sources)
    {
        _ = sourceFolder;
        var graph = new CallGraph();
        var list = sources.ToList();
        MetadataReference[] references = PlatformReferences();
        foreach (string set in SymbolSets)
        {
            var options = new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: Targets.Symbols(set));
            var trees = list.Select(s => CSharpSyntaxTree.ParseText(s.Text, options, s.RelativePath)).ToList();
            var compilation = CSharpCompilation.Create("Stringlet.Graph." + set, trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
            foreach (SyntaxTree tree in trees) graph.Add(compilation.GetSemanticModel(tree), tree);
        }
        return graph;
    }

    private static MetadataReference[] PlatformReferences() =>
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(p) is "mscorlib.dll" or "netstandard.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();

    private void Add(SemanticModel model, SyntaxTree tree)
    {
        string file = tree.FilePath;
        SyntaxNode root = tree.GetRoot();
        string[] lines = tree.GetText().Lines.Select(l => l.ToString()).ToArray();
        var layout = new FileLayout([], [], lines);
        if (!_layouts.TryGetValue(file, out List<FileLayout>? layouts)) _layouts[file] = layouts = [];
        layouts.Add(layout);

        foreach (BaseTypeDeclarationSyntax type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            if (model.GetDeclaredSymbol(type) is not INamedTypeSymbol typeSymbol) continue;
            string typeId = Id(typeSymbol);
            layout.Types.Add((Line(tree, type.Span.Start), Line(tree, type.Span.End), typeId));
        }

        foreach (MemberDeclarationSyntax decl in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            foreach (ISymbol symbol in Declared(model, decl))
            {
                string id = Id(symbol);
                if (symbol.ContainingType is null) continue;
                bool isApi = symbol.DeclaredAccessibility == Accessibility.Public && IsPublicType(symbol.ContainingType);
                if (!_members.ContainsKey(id))
                {
                    _members[id] = new GraphMember(id, Id(symbol.ContainingType), MemberName(symbol), isApi, file, Line(tree, decl.Span.Start), Line(tree, decl.Span.End));
                }
                layout.Members.Add((Line(tree, decl.Span.Start), Line(tree, decl.Span.End), Line(tree, decl.FullSpan.Start), id));
                foreach (ISymbol callee in References(model, decl)) AddEdge(id, Id(callee));
                // A public member that returns a library type (an enumerable, an enumerator) reaches all of that type:
                // callers use it through interfaces the graph cannot follow.
                if (symbol is IMethodSymbol { ReturnType: INamedTypeSymbol rt } && InSource(rt) && !SymbolEqualityComparer.Default.Equals(rt.OriginalDefinition, symbol.ContainingType.OriginalDefinition))
                {
                    foreach (ISymbol m in rt.OriginalDefinition.GetMembers().Where(InSource)) AddEdge(id, Id(m));
                }
                // An implementation of an interface or override of a base member in source stands in for it.
                foreach (ISymbol overridden in Overridden(symbol).Where(InSource)) AddEdge(Id(overridden), id);
            }
        }
    }

    private static IEnumerable<ISymbol> Declared(SemanticModel model, MemberDeclarationSyntax decl)
    {
        switch (decl)
        {
            case BaseFieldDeclarationSyntax field:
                foreach (VariableDeclaratorSyntax v in field.Declaration.Variables)
                    if (model.GetDeclaredSymbol(v) is ISymbol s) yield return s;
                break;
            case BaseMethodDeclarationSyntax or BasePropertyDeclarationSyntax or EnumMemberDeclarationSyntax:
                if (model.GetDeclaredSymbol(decl) is ISymbol m) yield return m;
                break;
        }
    }

    private static IEnumerable<ISymbol> References(SemanticModel model, SyntaxNode decl)
    {
        foreach (SyntaxNode node in decl.DescendantNodes())
        {
            switch (node)
            {
                case SimpleNameSyntax or ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax or ElementAccessExpressionSyntax
                    or BinaryExpressionSyntax or PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax or AssignmentExpressionSyntax
                    or CastExpressionSyntax or ConstructorInitializerSyntax or ImplicitElementAccessSyntax:
                    SymbolInfo info = model.GetSymbolInfo(node);
                    if (info.Symbol is not null) yield return info.Symbol;
                    foreach (ISymbol c in info.CandidateSymbols) yield return c;
                    break;
                case CommonForEachStatementSyntax forEach:
                    ForEachStatementInfo fe = model.GetForEachStatementInfo(forEach);
                    if (fe.GetEnumeratorMethod is not null) yield return fe.GetEnumeratorMethod;
                    if (fe.MoveNextMethod is not null) yield return fe.MoveNextMethod;
                    if (fe.CurrentProperty is not null) yield return fe.CurrentProperty;
                    break;
            }
            if (node is ExpressionSyntax expr && model.GetConversion(expr) is { IsUserDefined: true, MethodSymbol: IMethodSymbol conversion })
                yield return conversion;
        }
    }

    private static IEnumerable<ISymbol> Overridden(ISymbol symbol)
    {
        if (symbol is IMethodSymbol { OverriddenMethod: { } om }) yield return om;
        if (symbol is IPropertySymbol { OverriddenProperty: { } op }) yield return op;
        INamedTypeSymbol type = symbol.ContainingType;
        foreach (INamedTypeSymbol i in type.AllInterfaces)
            foreach (ISymbol im in i.GetMembers())
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(im), symbol)) yield return im;
    }

    private void AddEdge(string caller, string callee)
    {
        if (caller == callee) return;
        if (!_callers.TryGetValue(callee, out HashSet<string>? set)) _callers[callee] = set = new HashSet<string>(StringComparer.Ordinal);
        set.Add(caller);
    }

    /// <summary>Every member that can reach one of <paramref name="changed"/>, the changed members included.</summary>
    public HashSet<string> Reaching(IEnumerable<string> changed)
    {
        var seen = new HashSet<string>(changed, StringComparer.Ordinal);
        var queue = new Queue<string>(seen);
        while (queue.Count > 0)
        {
            string id = queue.Dequeue();
            if (!_callers.TryGetValue(id, out HashSet<string>? callers)) continue;
            foreach (string c in callers) if (seen.Add(c)) queue.Enqueue(c);
        }
        return seen;
    }

    /// <summary>
    /// The members the given changed lines (1-based, in the new text) fall in, under any symbol set. Lines in a type but
    /// in no member, other than blank or comment lines, change every member of that type; such lines outside any type
    /// change every member of the file.
    /// </summary>
    public HashSet<string> MembersAt(string file, IEnumerable<int> changedLines)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (!_layouts.TryGetValue(file, out List<FileLayout>? layouts)) return result;
        foreach (int line in changedLines)
        {
            bool resolved = false, trivia = false;
            string? typeId = null;
            foreach (FileLayout layout in layouts)
            {
                foreach (var m in layout.Members.Where(m => line >= m.Start && line <= m.End)) { result.Add(m.Id); resolved = true; }
                if (layout.Members.Any(m => line >= m.FullStart && line < m.Start)) trivia = true; // doc comment or attribute-free leading trivia
                var t = layout.Types.Where(t => line >= t.Start && line <= t.End).OrderBy(t => t.End - t.Start).FirstOrDefault();
                typeId ??= t.TypeId;
                if (line >= 1 && line <= layout.Lines.Length && IsTriviaLine(layout.Lines[line - 1])) trivia = true;
            }
            if (resolved || trivia) continue;
            IEnumerable<GraphMember> all = typeId is null ? _members.Values.Where(m => m.File == file) : _members.Values.Where(m => m.TypeId == typeId);
            foreach (GraphMember m in all) result.Add(m.Id);
        }
        return result;
    }

    private static bool IsTriviaLine(string line)
    {
        string t = line.Trim();
        return t.Length == 0 || t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith("/*", StringComparison.Ordinal) || t.StartsWith('*')
            || t.StartsWith("using ", StringComparison.Ordinal) || t.StartsWith("#region", StringComparison.Ordinal) || t.StartsWith("#endregion", StringComparison.Ordinal);
    }

    /// <summary>All members of the library, for a change the graph cannot narrow (a project file).</summary>
    public IEnumerable<string> AllMembers => _members.Keys;

    private static int Line(SyntaxTree tree, int position) => tree.GetLineSpan(new Microsoft.CodeAnalysis.Text.TextSpan(position, 0)).StartLinePosition.Line + 1;

    private static bool InSource(ISymbol s) => s.Locations.Any(l => l.IsInSource);

    private static bool IsPublicType(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
            if (t.DeclaredAccessibility != Accessibility.Public) return false;
        return true;
    }

    /// <summary>The member name benchmarks use: methods and properties by name, constructors by their type's name.</summary>
    private static string MemberName(ISymbol s) => s switch
    {
        IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor } m => m.ContainingType.Name,
        IMethodSymbol { AssociatedSymbol: { } p } => p.Name,
        _ => s.Name,
    };

    private static string Id(ISymbol s)
    {
        ISymbol d = s is IMethodSymbol { ReducedFrom: { } r } ? r : s;
        if (d is IMethodSymbol { AssociatedSymbol: IPropertySymbol or IEventSymbol } accessor) d = accessor.AssociatedSymbol!;
        d = d.OriginalDefinition;
        return d.GetDocumentationCommentId() ?? d.ToDisplayString();
    }

    public static string TypeIdOf(string fullName) => "T:" + fullName;
}
