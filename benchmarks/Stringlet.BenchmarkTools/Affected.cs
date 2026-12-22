using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stringlets.BenchmarkTools;

/// <summary>The public members a change reaches and the benchmark pairs that measure them.</summary>
internal sealed record Selection(IReadOnlyList<string> Members, IReadOnlyList<BenchmarkPair> Pairs)
{
    /// <summary>BenchmarkDotNet <c>--filter</c> globs, one per member and class: <c>*.StringletSearchReference.IndexOf_*</c>.</summary>
    public IReadOnlyList<string> Filters => Pairs.Select(p => $"*.{p.Class}.{p.Member}_*").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    public int CaseCount(int targets) => Pairs.Sum(p => Math.Max(1, p.Lengths.Count) * 2) * targets;
}

/// <summary>From a diff to the benchmarks it affects (design D8, spec: "Re-run only what a change affects").</summary>
internal static partial class Affected
{
    [GeneratedRegex(@"^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@", RegexOptions.CultureInvariant)]
    private static partial Regex HunkHeader();

    /// <summary>Changed lines per file (paths relative to the library folder, '/'), from <c>git diff --unified=0</c>.</summary>
    public static Dictionary<string, SortedSet<int>> ParseDiff(string diff, string libraryPrefix)
    {
        var files = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase);
        SortedSet<int>? current = null;
        foreach (string raw in diff.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.StartsWith("+++ ", StringComparison.Ordinal))
            {
                string path = line.Substring(4).Trim();
                if (path == "/dev/null") { current = null; continue; }
                if (path.StartsWith("b/", StringComparison.Ordinal)) path = path.Substring(2);
                path = path.StartsWith(libraryPrefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(libraryPrefix.Length) : path;
                if (!files.TryGetValue(path, out current)) files[path] = current = [];
                continue;
            }
            if (line.StartsWith("--- ", StringComparison.Ordinal) && line.EndsWith("/dev/null", StringComparison.Ordinal)) continue;
            Match m = HunkHeader().Match(line);
            if (!m.Success || current is null) continue;
            int start = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            int count = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
            if (count == 0)
            {
                // A pure deletion after line `start`: the lines on either side of the gap.
                current.Add(Math.Max(1, start));
                current.Add(start + 1);
            }
            else
            {
                for (int i = start; i < start + count; i++) current.Add(i);
            }
        }
        // A file deleted entirely ("+++ /dev/null") changes its callers, which show in their own files.
        return files;
    }

    /// <summary>The public members of <paramref name="type"/> (simple name, such as "Stringlet") that reach a changed line.</summary>
    public static SortedSet<string> Members(CallGraph graph, IReadOnlyDictionary<string, SortedSet<int>> changes, string type, IEnumerable<string>? otherChangedFiles = null)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);
        bool everything = false;
        foreach (var (file, lines) in changes)
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) changed.UnionWith(graph.MembersAt(file, lines));
            else if (file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".props", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)) everything = true;
        }
        foreach (string file in otherChangedFiles ?? [])
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) changed.UnionWith(graph.Members.Values.Where(m => string.Equals(m.File, file, StringComparison.OrdinalIgnoreCase)).Select(m => m.Id));
            else if (file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)) everything = true;
        }
        if (everything) changed.UnionWith(graph.AllMembers);

        string typeId = "T:Stringlets." + type;
        var members = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string id in graph.Reaching(changed))
        {
            if (graph.Members.TryGetValue(id, out GraphMember? m) && m.IsPublicApi && m.TypeId == typeId) members.Add(m.Name);
        }
        return members;
    }

    public static Selection Select(BenchmarkCatalog catalog, string type, IEnumerable<string> members)
    {
        var set = new HashSet<string>(members, StringComparer.Ordinal);
        BenchmarkPair[] pairs = catalog.Pairs.Where(p => p.Type == type && set.Contains(p.Member)).ToArray();
        return new Selection(set.Order(StringComparer.Ordinal).ToArray(), pairs);
    }

    /// <summary>
    /// The members a change since <paramref name="baseRef"/> (to the working tree, untracked files included) reaches,
    /// for every covered type.
    /// </summary>
    public static Selection ForRepository(RepoPaths paths, BenchmarkCatalog catalog, CallGraph graph, string baseRef)
    {
        var git = new Git(paths.Root);
        const string Prefix = "src/Stringlet/";
        Dictionary<string, SortedSet<int>> changes = ParseDiff(git.Diff(baseRef, Prefix), Prefix);
        string[] untracked = git.Untracked(Prefix).Select(f => f.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? f.Substring(Prefix.Length) : f).ToArray();
        var members = new List<string>();
        var pairs = new List<BenchmarkPair>();
        foreach (string type in catalog.Pairs.Select(p => p.Type).Distinct(StringComparer.Ordinal))
        {
            SortedSet<string> found = Members(graph, changes, type, untracked);
            Selection s = Select(catalog, type, found);
            members.AddRange(found.Select(m => type + "." + m));
            pairs.AddRange(s.Pairs);
        }
        return new Selection(members, pairs);
    }

    /// <summary>The oldest commit among stored results, the default base for <c>affected</c>; null when nothing is stored.</summary>
    public static string? OldestStoredCommit(RepoPaths paths, IReadOnlyDictionary<string, ResultFile> results)
    {
        var git = new Git(paths.Root);
        string[] commits = results.Values.SelectMany(f => f.Cases.Values).Select(c => c.Commit).Distinct(StringComparer.Ordinal).ToArray();
        string? oldest = null;
        foreach (string c in commits)
        {
            if (oldest is null || git.IsAncestor(c, oldest)) oldest = c;
        }
        return oldest;
    }

    /// <summary>
    /// Members whose stored results were measured before a change to code they reach (spec: "Timings never gate CI",
    /// staleness warning). Results marked dirty are always stale.
    /// </summary>
    public static SortedSet<string> Stale(RepoPaths paths, BenchmarkCatalog catalog, CallGraph graph, IReadOnlyDictionary<string, ResultFile> results)
    {
        var stale = new SortedSet<string>(StringComparer.Ordinal);
        var byCommit = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (PairCase c in FlagRule.Cases(catalog, results))
        {
            foreach (CaseResult r in new[] { c.Baseline, c.Stringlet })
            {
                string member = FlagRule.MemberKey(c.Pair);
                if (r.Dirty) { stale.Add(member); continue; }
                if (!byCommit.TryGetValue(r.Commit, out HashSet<string>? set)) byCommit[r.Commit] = set = new HashSet<string>(StringComparer.Ordinal);
                set.Add(member);
            }
        }
        foreach (var (commit, members) in byCommit)
        {
            Selection affected = ForRepository(paths, catalog, graph, commit);
            stale.UnionWith(members.Intersect(affected.Members, StringComparer.Ordinal));
        }
        return stale;
    }
}
