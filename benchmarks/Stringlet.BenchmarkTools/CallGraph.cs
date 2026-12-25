using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stringlets.BenchmarkTools;

/// <summary>A library source file: its path relative to <c>src/Stringlet</c>, with '/', and its text with LF line ends.</summary>
internal sealed record SourceText(string Path, string Text)
{
    /// <summary>The <c>.cs</c> files under <paramref name="folder"/> on disk (bin and obj excluded).</summary>
    public static SourceText[] FromFolder(string folder) =>
        Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Select(f => Create(System.IO.Path.GetRelativePath(folder, f), File.ReadAllText(f)))
            .Where(f => !f.Path.Split('/').Any(p => p is "bin" or "obj")).ToArray();

    public static SourceText Create(string path, string text) => new(path.Replace('\\', '/'), text.Replace("\r\n", "\n", StringComparison.Ordinal));
}

/// <summary>A declared member of the library: a method, constructor, operator, property, indexer, event or field.</summary>
internal sealed record GraphMember(string Id, string TypeId, string Name, bool IsPublicApi);

/// <summary>
/// Which library members reach which (design D8) and what each member's code is, as one measured target compiles
/// <c>src/Stringlet</c>. Members are keyed by documentation ID, so two graphs can be compared wherever the code sits.
/// </summary>
internal sealed class CallGraph
{
    private readonly Dictionary<string, HashSet<string>> _callers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GraphMember> _members = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _code = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TypeParts> _types = new(StringComparer.Ordinal);

    /// <summary>A type's declaration without its members, gathered over its partial declarations.</summary>
    private sealed class TypeParts
    {
        public SortedSet<string> Header { get; } = new(StringComparer.Ordinal);
        public List<string> InstanceFields { get; } = [];
        public string Code => string.Join('\n', Header) + "\n" + string.Join('\n', InstanceFields);
    }

    public IReadOnlyDictionary<string, GraphMember> Members => _members;

    /// <summary>Builds the graph for <paramref name="target"/> from the library's source files.</summary>
    public static CallGraph Build(IEnumerable<SourceText> sources, string target)
    {
        var graph = new CallGraph();
        var options = new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: Targets.LibrarySymbols(target));
        // Compiled in path order, as the SDK does: it decides the order of a partial type's fields.
        var trees = sources.OrderBy(s => s.Path, StringComparer.Ordinal).Select(s => CSharpSyntaxTree.ParseText(s.Text, options, s.Path)).ToList();
        var compilation = CSharpCompilation.Create("Stringlet.Graph." + target, trees, PlatformReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
        foreach (SyntaxTree tree in trees) graph.Add(compilation.GetSemanticModel(tree), tree);
        return graph;
    }

    /// <summary>
    /// The members and types of this graph that are new or whose code differs from <paramref name="old"/>. Files,
    /// positions, comments and whitespace don't count. A type whose own declaration differs changes all its members.
    /// A removed member shows in its callers, whose code now names something else.
    /// </summary>
    public HashSet<string> ChangedSince(CallGraph old)
    {
        var changed = new HashSet<string>(_code.Where(kv => !old._code.TryGetValue(kv.Key, out string? before) || before != kv.Value).Select(kv => kv.Key), StringComparer.Ordinal);
        var types = new HashSet<string>(_types.Where(kv => !old._types.TryGetValue(kv.Key, out TypeParts? before) || before.Code != kv.Value.Code).Select(kv => kv.Key), StringComparer.Ordinal);
        changed.UnionWith(types);
        changed.UnionWith(_members.Values.Where(m => types.Contains(m.TypeId)).Select(m => m.Id));
        return changed;
    }

    private static MetadataReference[] PlatformReferences() =>
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(p) is "mscorlib.dll" or "netstandard.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();

    private void Add(SemanticModel model, SyntaxTree tree)
    {
        SyntaxNode root = tree.GetRoot();
        foreach (MemberDeclarationSyntax type in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            if (type is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax) || model.GetDeclaredSymbol(type) is not ISymbol typeSymbol) continue;
            AddType(Id(typeSymbol), type);
        }

        foreach (MemberDeclarationSyntax decl in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            foreach (ISymbol symbol in Declared(model, decl))
            {
                string id = Id(symbol);
                if (symbol.ContainingType is null) continue;
                bool isApi = symbol.DeclaredAccessibility == Accessibility.Public && IsPublicType(symbol.ContainingType);
                _members.TryAdd(id, new GraphMember(id, Id(symbol.ContainingType), MemberName(symbol), isApi));
                var callees = new SortedSet<string>(References(model, decl).Select(Id), StringComparer.Ordinal);
                foreach (string callee in callees) AddEdge(id, callee);
                // The members the code resolves to are part of it: the same text can bind to another overload.
                _code[id] = _code.GetValueOrDefault(id) + Tokens(decl) + "\n" + string.Join('\n', callees) + "\n";
                // A public member that returns a library type (an enumerable, an enumerator) reaches all of that type:
                // callers use it through interfaces the graph cannot follow. The type's own members, and those of a type nested
                // in it, are parts of it and don't.
                if (symbol is IMethodSymbol { ReturnType: INamedTypeSymbol rt } && InSource(rt) && !IsWithin(symbol.ContainingType, rt))
                {
                    foreach (ISymbol m in rt.OriginalDefinition.GetMembers().Where(InSource)) AddEdge(id, Id(m));
                }
                // An implementation of an interface or override of a base member in source stands in for it.
                foreach (ISymbol overridden in Overridden(symbol).Where(InSource)) AddEdge(Id(overridden), id);
            }
        }
    }

    private void AddType(string id, MemberDeclarationSyntax type)
    {
        if (!_types.TryGetValue(id, out TypeParts? parts)) _types[id] = parts = new TypeParts();
        if (type is not TypeDeclarationSyntax declaration)
        {
            parts.Header.Add(type is EnumDeclarationSyntax ? Tokens(type.AttributeLists) + ((EnumDeclarationSyntax)type).BaseList : Tokens(type));
            return;
        }
        // Splitting a type into partial declarations does not change it, so "partial" and repeated modifiers don't count.
        parts.Header.UnionWith(declaration.Modifiers.Where(m => !m.IsKind(SyntaxKind.PartialKeyword)).Select(m => m.Text));
        parts.Header.UnionWith(declaration.AttributeLists.Select(Tokens));
        parts.Header.UnionWith(declaration.ConstraintClauses.Select(Tokens));
        if (declaration.BaseList is not null) parts.Header.UnionWith(declaration.BaseList.Types.Select(Tokens));
        if (declaration.ParameterList is not null) parts.Header.Add(Tokens(declaration.ParameterList));
        // Instance fields, in order, are the type's layout, which every use of the type depends on.
        parts.InstanceFields.AddRange(declaration.Members.OfType<FieldDeclarationSyntax>()
            .Where(f => !f.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))).Select(Tokens));
    }

    /// <summary>A node's code as this target compiles it: no comments, whitespace or inactive branches.</summary>
    private static string Tokens(SyntaxNode node) => string.Join(' ', node.DescendantTokens().Select(t => t.Text));

    private static string Tokens<T>(SyntaxList<T> nodes) where T : SyntaxNode => string.Join(' ', nodes.Select(Tokens));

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

    /// <summary>All members of the library, for a change the graph cannot narrow (a project file).</summary>
    public IEnumerable<string> AllMembers => _members.Keys;

    private static bool InSource(ISymbol s) => s.Locations.Any(l => l.IsInSource);

    /// <summary>Whether <paramref name="type"/> is <paramref name="outer"/> or nested in it.</summary>
    private static bool IsWithin(INamedTypeSymbol type, INamedTypeSymbol outer)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
            if (SymbolEqualityComparer.Default.Equals(t.OriginalDefinition, outer.OriginalDefinition)) return true;
        return false;
    }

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
