using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>
/// Every public member of a covered type has a benchmark pair or a stated reason (spec benchmarks-reference: "Every
/// public member is benchmarked or excused").
/// </summary>
public class CoverageTests
{
    internal static readonly RepoPaths Paths = RepoPaths.Find(AppContext.BaseDirectory);

    /// <summary>The types the reference covers, by the name used in coverage keys and benchmark categories.</summary>
    private static readonly Dictionary<string, Type> Covered = new(StringComparer.Ordinal) { ["Stringlet"] = typeof(Stringlet) };

    /// <summary>Public member names declared on <paramref name="type"/>: methods, properties, fields and constructors (by
    /// the type's name); operators and nested types are left out.</summary>
    internal static SortedSet<string> PublicMembers(Type type)
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var names = new SortedSet<string>(StringComparer.Ordinal);
        names.UnionWith(type.GetMethods(Declared).Where(m => !m.IsSpecialName).Select(m => m.Name));
        names.UnionWith(type.GetProperties(Declared).Where(p => p.GetIndexParameters().Length == 0).Select(p => p.Name));
        names.UnionWith(type.GetFields(Declared).Select(f => f.Name));
        if (type.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Length > 0 || type.IsValueType) names.Add(type.Name);
        return names;
    }

    [Test]
    public async Task EveryPublicMemberHasAPairOrAReason()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(Paths);
        CoverageList coverage = CoverageList.Load(Paths);
        var missing = new List<string>();
        foreach (var (name, type) in Covered)
        {
            var benchmarked = catalog.Pairs.Where(p => p.Type == name).Select(p => p.Member).ToHashSet(StringComparer.Ordinal);
            missing.AddRange(PublicMembers(type).Select(m => $"{name}.{m}")
                .Where(key => !benchmarked.Contains(key.Substring(name.Length + 1)) && !coverage.NotBenchmarked.ContainsKey(key)));
        }
        await Assert.That(missing).IsEmpty().Because("each public member needs a pair in benchmarks/Stringlet.Benchmarks/Reference or a notBenchmarked entry in benchmarks/coverage.json");
    }

    [Test]
    public async Task EveryEntryAndPairNamesARealMember()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(Paths);
        CoverageList coverage = CoverageList.Load(Paths);
        var stale = new List<string>();
        foreach (string key in coverage.NotBenchmarked.Keys.Concat(coverage.Explanations.Keys))
        {
            string[] parts = key.Split('.', 2);
            if (parts.Length != 2 || !Covered.TryGetValue(parts[0], out Type? type) || !PublicMembers(type).Contains(parts[1])) stale.Add("coverage.json: " + key);
        }
        foreach (BenchmarkPair pair in catalog.Pairs)
        {
            if (!Covered.TryGetValue(pair.Type, out Type? type) || !PublicMembers(type).Contains(pair.Member)) stale.Add($"{pair.Class}.{pair.StringletMethod}: no public {pair.Type}.{pair.Member}");
        }
        foreach (var (name, _) in Covered)
        {
            var both = catalog.Pairs.Where(p => p.Type == name).Select(p => $"{name}.{p.Member}").Intersect(coverage.NotBenchmarked.Keys, StringComparer.Ordinal);
            stale.AddRange(both.Select(k => k + ": benchmarked and also listed as not benchmarked"));
        }
        await Assert.That(stale).IsEmpty();
    }

    [Test]
    public async Task BenchmarkNamesFollowTheConvention()
    {
        await Assert.That(BenchmarkCatalog.Load(Paths).Problems).IsEmpty();
    }

    [Test]
    public async Task TypesNotYetMeasuredArePublicAndUncovered()
    {
        CoverageList coverage = CoverageList.Load(Paths);
        var publicTypes = typeof(Stringlet).Assembly.GetExportedTypes().Select(t => t.Name.Split('`')[0]).ToHashSet(StringComparer.Ordinal);
        await Assert.That(coverage.NotYetMeasured.Where(t => !publicTypes.Contains(t) || Covered.ContainsKey(t)).ToArray()).IsEmpty();
    }
}
