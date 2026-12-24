using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools;

/// <summary>The public members a change reaches and the benchmark pairs that measure them.</summary>
internal sealed record Selection(IReadOnlyList<string> Members, IReadOnlyList<BenchmarkPair> Pairs)
{
    /// <summary>BenchmarkDotNet <c>--filter</c> globs, one per member and class: <c>*.StringletSearchReference.IndexOf_*</c>.</summary>
    public IReadOnlyList<string> Filters => Pairs.Select(p => $"*.{p.Class}.{p.Member}_*").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    public int CaseCount(int targets) => Pairs.Sum(p => Math.Max(1, p.Lengths.Count) * 2) * targets;
}

/// <summary>The library's call graphs, one per target, for the working tree and for past commits; each is built once.</summary>
internal sealed class LibraryGraphs(RepoPaths paths)
{
    private const string Folder = "src/Stringlet";
    private readonly Git _git = new(paths.Root);
    private readonly Dictionary<string, SourceText[]> _sources = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Commit, string Target), CallGraph> _graphs = [];

    public CallGraph Current(string target) => Get("", target);

    public CallGraph At(string commit, string target) => Get(commit, target);

    /// <summary>True when a project file changed: the graph cannot say what that reaches, so everything is affected.</summary>
    public bool ProjectChangedSince(string commit) =>
        _git.ChangedFiles(commit, Folder).Any(f => f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
            || f.EndsWith(".props", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".targets", StringComparison.OrdinalIgnoreCase));

    /// <summary>Builds the graphs that comparing the working tree with these commits needs, a few at a time.</summary>
    public void Load(IEnumerable<(string Commit, string Target)> comparisons)
    {
        var missing = comparisons.SelectMany(c => new[] { c, ("", c.Target) }).Distinct().Where(k => !_graphs.ContainsKey(k)).ToArray();
        foreach (var (commit, _) in missing) Sources(commit);
        var built = new CallGraph[missing.Length];
        Parallel.For(0, missing.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => built[i] = CallGraph.Build(_sources[missing[i].Item1], missing[i].Item2));
        for (int i = 0; i < missing.Length; i++) _graphs[missing[i]] = built[i];
    }

    private CallGraph Get(string commit, string target)
    {
        if (!_graphs.ContainsKey((commit, target))) Load([(commit, target)]);
        return _graphs[(commit, target)];
    }

    private SourceText[] Sources(string commit) =>
        _sources.TryGetValue(commit, out SourceText[]? sources) ? sources
        : _sources[commit] = commit.Length == 0 ? SourceText.FromFolder(paths.LibrarySource) : _git.SourcesAt(commit, Folder);
}

/// <summary>From a change to the benchmarks it affects (design D8, spec: "Re-run only what a change affects").</summary>
internal static class Affected
{
    /// <summary>
    /// The public members of <paramref name="type"/> (simple name, such as "Stringlet") whose code, or code they reach,
    /// differs between two graphs of the same target.
    /// </summary>
    public static SortedSet<string> Members(CallGraph before, CallGraph now, string type) => Members(now, now.ChangedSince(before), type);

    private static SortedSet<string> Members(CallGraph graph, IEnumerable<string> changed, string type)
    {
        string typeId = "T:Stringlets." + type;
        var members = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string id in graph.Reaching(changed))
        {
            if (graph.Members.TryGetValue(id, out GraphMember? m) && m.IsPublicApi && m.TypeId == typeId) members.Add(m.Name);
        }
        return members;
    }

    /// <summary>The pairs of the given members that <paramref name="target"/> measures.</summary>
    public static Selection Select(BenchmarkCatalog catalog, string type, IEnumerable<string> members, string target)
    {
        var set = new HashSet<string>(members, StringComparer.Ordinal);
        BenchmarkPair[] pairs = catalog.Pairs.Where(p => p.Type == type && p.Targets.Contains(target) && set.Contains(p.Member)).ToArray();
        return new Selection(set.Order(StringComparer.Ordinal).ToArray(), pairs);
    }

    /// <summary>
    /// The members a change since <paramref name="commit"/> (to the working tree, untracked files included) reaches on
    /// <paramref name="target"/>, for every covered type.
    /// </summary>
    public static Selection Since(LibraryGraphs graphs, BenchmarkCatalog catalog, string commit, string target)
    {
        CallGraph now = graphs.Current(target);
        IEnumerable<string> changed = graphs.ProjectChangedSince(commit) ? now.AllMembers : now.ChangedSince(graphs.At(commit, target));
        var members = new List<string>();
        var pairs = new List<BenchmarkPair>();
        foreach (string type in catalog.Pairs.Select(p => p.Type).Distinct(StringComparer.Ordinal))
        {
            SortedSet<string> found = Members(now, changed, type);
            members.AddRange(found.Select(m => type + "." + m));
            pairs.AddRange(Select(catalog, type, found, target).Pairs);
        }
        return new Selection(members, pairs);
    }

    /// <summary>The oldest commit among a target's stored results, the default base for <c>affected</c>; null when nothing is stored.</summary>
    public static string? OldestStoredCommit(RepoPaths paths, ResultFile results)
    {
        var git = new Git(paths.Root);
        string? oldest = null;
        foreach (string c in results.Cases.Values.Select(c => c.Commit).Distinct(StringComparer.Ordinal))
        {
            if (oldest is null || git.IsAncestor(c, oldest)) oldest = c;
        }
        return oldest;
    }

    /// <summary>
    /// Members whose stored results were measured before a change to code they reach, each with the targets that
    /// applies to (spec: "Timings never gate CI", staleness warning). Results marked dirty are always stale.
    /// </summary>
    public static SortedDictionary<string, SortedSet<string>> Stale(LibraryGraphs graphs, BenchmarkCatalog catalog, IReadOnlyDictionary<string, ResultFile> results)
    {
        var stale = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        void Add(string member, string target)
        {
            if (!stale.TryGetValue(member, out SortedSet<string>? targets)) stale[member] = targets = new SortedSet<string>(StringComparer.Ordinal);
            targets.Add(target);
        }
        var measured = new Dictionary<(string Commit, string Target), HashSet<string>>();
        foreach (PairCase c in FlagRule.Cases(catalog, results))
        {
            foreach (CaseResult r in new[] { c.Baseline, c.Stringlet })
            {
                string member = FlagRule.MemberKey(c.Pair);
                if (r.Dirty) { Add(member, c.Target); continue; }
                if (!measured.TryGetValue((r.Commit, c.Target), out HashSet<string>? set)) measured[(r.Commit, c.Target)] = set = new HashSet<string>(StringComparer.Ordinal);
                set.Add(member);
            }
        }
        graphs.Load(measured.Keys);
        foreach (var ((commit, target), members) in measured)
        {
            foreach (string member in members.Intersect(Since(graphs, catalog, commit, target).Members, StringComparer.Ordinal)) Add(member, target);
        }
        return stale;
    }
}
