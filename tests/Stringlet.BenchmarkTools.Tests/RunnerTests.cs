using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>The run guard and selection by filter (design D7, spec: "Runs measure committed code").</summary>
public class RunnerTests
{
    [Test]
    public async Task RefusesUncommittedLibraryCodeUnlessAllowed()
    {
        await Assert.That(Runner.DirtyTreeError([], allowDirty: false)).IsNull();
        string? error = Runner.DirtyTreeError(["src/Stringlet/Stringlet.cs"], allowDirty: false);
        await Assert.That(error).IsNotNull();
        await Assert.That(error!).Contains("src/Stringlet/Stringlet.cs");
        await Assert.That(Runner.DirtyTreeError(["src/Stringlet/Stringlet.cs"], allowDirty: true)).IsNull();
    }

    [Test]
    public async Task SelectsPairsByFilterGlob()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(CoverageTests.Paths);
        Selection all = Runner.FromGlobs(catalog, ["*"]);
        await Assert.That(all.Pairs.Count).IsEqualTo(catalog.Pairs.Count);

        Selection left = Runner.FromGlobs(catalog, ["*.StringletSliceReference.Left_*"]);
        await Assert.That(left.Pairs.Select(p => p.Member).ToArray()).IsEquivalentTo(new[] { "Left" });
        await Assert.That(left.CaseCount(targets: 3)).IsEqualTo(18);
        await Assert.That(left.Filters.Single()).IsEqualTo("*.StringletSliceReference.Left_*");

        Selection indexOf = Runner.FromGlobs(catalog, ["*.IndexOf_*"]);
        await Assert.That(indexOf.Pairs.All(p => p.Member == "IndexOf")).IsTrue();
        await Assert.That(indexOf.Pairs.Count).IsEqualTo(4);
    }
}

/// <summary>Run times read from BenchmarkDotNet's log, stored per class, and used for the estimate.</summary>
public class RunTimesTests
{
    private static readonly string[] Log =
    [
        "// * Export *",
        @"  artifacts\benchmarks-reference\net10.0\results\Stringlets.Benchmarks.Reference.StringletCasingReference-report-full.json",
        "// * Summary *",
        "Run time: 00:17:14 (1034.34 sec), executed benchmarks: 72",
        "// * Export *",
        @"  artifacts\benchmarks-reference\net10.0\results\Stringlets.Benchmarks.Reference.StringletParseReference-report-full.json",
        "Run time: 00:05:27 (327.22 sec), executed benchmarks: 20",
        "Global total time: 00:22:41 (1361.56 sec), executed benchmarks: 92",
    ];

    [Test]
    public async Task ReadsEachClassRunTimeFromTheLog()
    {
        var date = new System.DateOnly(2026, 12, 22);
        var times = RunTimes.ReadLog(Log, date);
        await Assert.That(times.Keys.Order(System.StringComparer.Ordinal).ToArray()).IsEquivalentTo(new[] { "StringletCasingReference", "StringletParseReference" });
        await Assert.That(times["StringletCasingReference"]).IsEqualTo(new ClassRunTime(1034.3, 72, date));
        await Assert.That(times["StringletParseReference"].Cases).IsEqualTo(20);
    }

    [Test]
    public async Task ReadsTheLogBenchmarkDotNetNamesAfterASingleClass()
    {
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "stringlet-runtimes-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(folder);
        try
        {
            System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "Stringlets.Benchmarks.Reference.StringletCasingReference-20261222-133558.log"), Log);
            var times = RunTimes.ReadArtifacts(folder, default);
            await Assert.That(times.Count).IsEqualTo(2);
        }
        finally { System.IO.Directory.Delete(folder, recursive: true); }
    }

    [Test]
    public async Task EstimatesFromMeasuredTimesAndFallsBackToTheDefault()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(CoverageTests.Paths);
        Selection left = Runner.FromGlobs(catalog, ["*.StringletSliceReference.Left_*"]);
        var times = new RunTimes();
        await Assert.That(times.Estimate(left, ["net10.0"])).IsEqualTo(RunTimes.SecondsPerTarget + 6 * RunTimes.DefaultSecondsPerCase);

        times.Merge("net10.0", new System.Collections.Generic.Dictionary<string, ClassRunTime> { ["StringletSliceReference"] = new(200, 100, default) });
        await Assert.That(times.Estimate(left, ["net10.0"])).IsEqualTo(RunTimes.SecondsPerTarget + 6 * 2.0);
        await Assert.That(times.Estimate(left, ["net10.0", "net48"])).IsEqualTo(2 * RunTimes.SecondsPerTarget + 6 * 2.0 + 6 * RunTimes.DefaultSecondsPerCase);
        await Assert.That(Runner.Estimate(left, ["net10.0"], times)).IsEqualTo("1 pairs, 6 cases over 1 target(s): about 2 min.");
    }

    [Test]
    public async Task CheckedInRunTimesCoverEveryClassOnEveryTarget()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(CoverageTests.Paths);
        RunTimes times = RunTimes.Load(CoverageTests.Paths);
        foreach (string target in Targets.All)
        foreach (string cls in catalog.Pairs.Where(p => p.Targets.Contains(target)).Select(p => p.Class).Distinct())
            await Assert.That(times.Targets[target].ContainsKey(cls)).IsTrue();
    }
}
