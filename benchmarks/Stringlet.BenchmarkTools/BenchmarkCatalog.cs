using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stringlets.BenchmarkTools;

/// <summary>Which side of a pair a benchmark method times (design D1).</summary>
internal enum Side { Baseline, Stringlet }

/// <summary>
/// A benchmark method name split by the reference convention <c>&lt;Member&gt;[_&lt;Variant&gt;]_string|_Stringlet</c>
/// (design D1). The variant may itself hold several parts, such as <c>IgnoreCase_NonAscii</c>.
/// </summary>
internal readonly record struct BenchmarkName(string Member, string Variant, Side Side)
{
    public static bool TryParse(string method, out BenchmarkName name)
    {
        name = default;
        string[] parts = method.Split('_');
        if (parts.Length < 2 || parts.Any(p => p.Length == 0)) return false;
        Side? side = parts[^1] switch { "string" => Side.Baseline, "Stringlet" => Side.Stringlet, _ => null };
        if (side is null || !char.IsUpper(parts[0][0])) return false;
        name = new BenchmarkName(parts[0], string.Join('_', parts[1..^1]), side.Value);
        return true;
    }

    public string MethodName => (Variant.Length == 0 ? Member : Member + "_" + Variant) + (Side == Side.Baseline ? "_string" : "_Stringlet");
}

/// <summary>A baseline and a Stringlet benchmark for one member and variant, in one class.</summary>
internal sealed record BenchmarkPair(string Type, string Class, string Member, string Variant, IReadOnlyList<int> Lengths, IReadOnlySet<string> Targets)
{
    public string BaselineMethod => new BenchmarkName(Member, Variant, Side.Baseline).MethodName;
    public string StringletMethod => new BenchmarkName(Member, Variant, Side.Stringlet).MethodName;

    /// <summary>"IndexOf (IgnoreCase)" for a variant, "IndexOf" for the main pair.</summary>
    public string Title => Variant.Length == 0 ? Member : $"{Member} ({Variant.Replace('_', ' ')})";

    /// <summary>The result-file case keys for one side, one per length (or one when the class has no Length).</summary>
    public IEnumerable<string> CaseKeys(Side side) =>
        Lengths.Count == 0 ? [CaseKey(Class, side == Side.Baseline ? BaselineMethod : StringletMethod, null)]
        : Lengths.Select(l => CaseKey(Class, side == Side.Baseline ? BaselineMethod : StringletMethod, l));

    public static string CaseKey(string cls, string method, int? length) => length is null ? $"{cls}.{method}" : $"{cls}.{method}|Length={length.Value.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>
/// The reference benchmarks, read from the source of <c>benchmarks/Stringlet.Benchmarks/Reference</c> once per target so
/// a method under <c>#if</c> is known to be missing there (spec: "Targets measured").
/// </summary>
internal sealed class BenchmarkCatalog
{
    private BenchmarkCatalog(IReadOnlyList<BenchmarkPair> pairs, IReadOnlyList<string> problems)
    {
        Pairs = pairs;
        Problems = problems;
    }

    public IReadOnlyList<BenchmarkPair> Pairs { get; }

    /// <summary>Benchmark methods that break the naming convention or have no partner.</summary>
    public IReadOnlyList<string> Problems { get; }

    public static BenchmarkCatalog Load(RepoPaths paths) => FromSources(
        Directory.EnumerateFiles(paths.ReferenceSource, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(f => (f, File.ReadAllText(f))));

    public static BenchmarkCatalog FromSources(IEnumerable<(string Path, string Text)> sources)
    {
        var files = sources.ToList();
        // (type, class, method) -> lengths and the targets it compiles on
        var methods = new SortedDictionary<(string Type, string Class, string Method), (int[] Lengths, SortedSet<string> Targets)>();
        var problems = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string target in Targets.All)
        {
            var options = new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: Targets.Symbols(target));
            foreach ((string path, string text) in files)
            {
                SyntaxNode root = CSharpSyntaxTree.ParseText(text, options, path).GetRoot();
                foreach (ClassDeclarationSyntax cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
                {
                    string? type = ReferenceType(cls);
                    if (type is null) continue;
                    int[] lengths = Lengths(cls);
                    foreach (MethodDeclarationSyntax m in cls.Members.OfType<MethodDeclarationSyntax>().Where(HasAttribute("Benchmark")))
                    {
                        var key = (type, cls.Identifier.Text, m.Identifier.Text);
                        if (!methods.TryGetValue(key, out var entry)) methods[key] = entry = (lengths, new SortedSet<string>(StringComparer.Ordinal));
                        entry.Targets.Add(target);
                    }
                }
            }
        }

        var pairs = new List<BenchmarkPair>();
        foreach (var group in methods.GroupBy(kv => (kv.Key.Type, kv.Key.Class)))
        {
            var byName = new Dictionary<(string Member, string Variant), (string? Baseline, string? Stringlet, int[] Lengths, SortedSet<string> Targets)>();
            foreach (var kv in group)
            {
                if (!BenchmarkName.TryParse(kv.Key.Method, out BenchmarkName name))
                {
                    problems.Add($"{kv.Key.Class}.{kv.Key.Method}: not <Member>[_<Variant>]_string or _Stringlet");
                    continue;
                }
                byName.TryGetValue((name.Member, name.Variant), out var slot);
                if (name.Side == Side.Baseline) slot.Baseline = kv.Key.Method; else slot.Stringlet = kv.Key.Method;
                slot.Lengths = kv.Value.Lengths;
                slot.Targets = slot.Targets is null ? new SortedSet<string>(kv.Value.Targets, StringComparer.Ordinal) : new SortedSet<string>(slot.Targets.Intersect(kv.Value.Targets), StringComparer.Ordinal);
                byName[(name.Member, name.Variant)] = slot;
            }
            foreach (var ((member, variant), slot) in byName.OrderBy(kv => kv.Key.Member, StringComparer.Ordinal).ThenBy(kv => kv.Key.Variant, StringComparer.Ordinal))
            {
                if (slot.Baseline is null || slot.Stringlet is null)
                {
                    problems.Add($"{group.Key.Class}.{slot.Baseline ?? slot.Stringlet}: no partner ({(slot.Baseline is null ? "_string" : "_Stringlet")} missing)");
                    continue;
                }
                pairs.Add(new BenchmarkPair(group.Key.Type, group.Key.Class, member, variant, slot.Lengths, slot.Targets));
            }
        }
        return new BenchmarkCatalog(pairs, problems.ToList());
    }

    /// <summary>The covered type named by <c>[BenchmarkCategory("Reference", "&lt;Type&gt;")]</c>, or null for other classes.</summary>
    private static string? ReferenceType(ClassDeclarationSyntax cls)
    {
        foreach (AttributeSyntax a in cls.AttributeLists.SelectMany(l => l.Attributes))
        {
            if (Name(a) != "BenchmarkCategory" || a.ArgumentList is null) continue;
            string[] args = a.ArgumentList.Arguments.Select(x => x.Expression).OfType<LiteralExpressionSyntax>().Select(l => l.Token.ValueText).ToArray();
            if (args.Length == 2 && args[0] == "Reference") return args[1];
        }
        return null;
    }

    private static int[] Lengths(ClassDeclarationSyntax cls)
    {
        foreach (PropertyDeclarationSyntax p in cls.Members.OfType<PropertyDeclarationSyntax>().Where(p => p.Identifier.Text == "Length"))
        {
            AttributeSyntax? a = p.AttributeLists.SelectMany(l => l.Attributes).FirstOrDefault(x => Name(x) == "Params");
            if (a?.ArgumentList is null) continue;
            return a.ArgumentList.Arguments.Select(x => x.Expression).OfType<LiteralExpressionSyntax>()
                .Select(l => Convert.ToInt32(l.Token.Value, CultureInfo.InvariantCulture)).ToArray();
        }
        return [];
    }

    private static Func<MethodDeclarationSyntax, bool> HasAttribute(string name) =>
        m => m.AttributeLists.SelectMany(l => l.Attributes).Any(a => Name(a) == name);

    private static string Name(AttributeSyntax a)
    {
        string n = a.Name switch { QualifiedNameSyntax q => q.Right.Identifier.Text, SimpleNameSyntax s => s.Identifier.Text, _ => a.Name.ToString() };
        return n.EndsWith("Attribute", StringComparison.Ordinal) ? n[..^"Attribute".Length] : n;
    }
}
