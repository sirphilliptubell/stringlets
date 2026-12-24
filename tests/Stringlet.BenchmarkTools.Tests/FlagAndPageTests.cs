using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>The ADR 0002 bar (design D9) and the generated page (design D10).</summary>
public class FlagAndPageTests
{
    private static CaseResult Result(double mean, double error = 0.1, long allocated = 0) => new(mean, error, allocated, ".NET 10.0.0", "2026-12-22", "abc", false);

    [Test]
    [Arguments(6.1, 8.1, false)] // a fixed 2 ns delegation overhead
    [Arguments(160.0, 200.0, true)] // 25% and 40 ns slower
    [Arguments(5.0, 6.5, false)] // 30% slower but only 1.5 ns
    [Arguments(100.0, 105.0, false)] // within 10%
    [Arguments(100.0, 50.0, false)]
    public async Task FlagsSlowerResults(double baseline, double stringlet, bool flagged)
    {
        await Assert.That(FlagRule.IsSlower(Result(baseline), Result(stringlet))).IsEqualTo(flagged);
    }

    [Test]
    [Arguments(100.0, 40.0, true)]
    [Arguments(100.0, 55.0, false)]
    public async Task MarksMuchFasterResults(double baseline, double stringlet, bool much)
    {
        await Assert.That(FlagRule.IsMuchFaster(Result(baseline, error: 2), Result(stringlet, error: 2))).IsEqualTo(much);
    }

    [Test]
    public async Task ErrorsCanClearAFlag()
    {
        await Assert.That(FlagRule.IsSlower(Result(100, error: 10), Result(125, error: 10))).IsFalse();
    }

    private const string Fixture = """
        [BenchmarkCategory("Reference", "Stringlet")]
        public class SearchReference
        {
            [Params(8, 32)] public int Length { get; set; }
            [Benchmark] public int IndexOf_string() => 0;
            [Benchmark] public int IndexOf_Stringlet() => 0;
            [Benchmark] public int Left_string() => 0;
            [Benchmark] public int Left_Stringlet() => 0;
            [Benchmark] public int Trim_string() => 0;
            [Benchmark] public int Trim_Stringlet() => 0;
        #if NET
            [Benchmark] public int EnumerateRunes_string() => 0;
            [Benchmark] public int EnumerateRunes_Stringlet() => 0;
        #endif
        }
        """;

    private static (BenchmarkCatalog, Dictionary<string, ResultFile>) Sample()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.FromSources([("Fixture.cs", Fixture)]);
        var net10 = new ResultFile { Target = "net10.0", Machine = new Machine("Test CPU", 8, 16, "Windows") };
        void Add(string method, int length, CaseResult r) => net10.Cases[BenchmarkPair.CaseKey("SearchReference", method, length)] = r;
        Add("IndexOf_string", 8, Result(10)); Add("IndexOf_Stringlet", 8, Result(5));
        Add("IndexOf_string", 32, Result(20)); Add("IndexOf_Stringlet", 32, Result(40)); // flagged
        Add("Left_string", 8, Result(10, allocated: 32)); Add("Left_Stringlet", 8, Result(1));
        Add("Trim_string", 8, Result(10)); Add("Trim_Stringlet", 8, Result(10, allocated: 8)); // allocates more
        Add("EnumerateRunes_string", 8, Result(20, allocated: 40)); Add("EnumerateRunes_Stringlet", 8, Result(16, allocated: 24)); // faster, not twice as fast; fewer bytes
        return (catalog, new Dictionary<string, ResultFile>(StringComparer.Ordinal) { ["net10.0"] = net10 });
    }

    [Test]
    public async Task CheckNeedsAnExplanationForEachFlaggedMemberAndNoMore()
    {
        var (catalog, results) = Sample();
        var coverage = new CoverageList();
        CheckReport report = Checker.Check(catalog, coverage, results);
        await Assert.That(report.Failures.Count).IsEqualTo(2);
        await Assert.That(report.Failures.Any(f => f.StartsWith("Stringlet.IndexOf ", StringComparison.Ordinal))).IsTrue();
        await Assert.That(report.Failures.Any(f => f.StartsWith("Stringlet.Trim ", StringComparison.Ordinal))).IsTrue();

        coverage.Explanations["Stringlet.IndexOf"] = "because";
        coverage.Explanations["Stringlet.Trim"] = "because";
        coverage.Explanations["Stringlet.Left"] = "not flagged";
        report = Checker.Check(catalog, coverage, results);
        await Assert.That(report.Failures.Single()).Contains("Stringlet.Left has an explanation");
    }

    [Test]
    public async Task ScoresAreTheGeometricMeanOfTimesAndTheRatioOfTotalBytes()
    {
        var (catalog, results) = Sample();
        TargetScore score = TargetScore.Compute(catalog, results)["net10.0"];
        // Ratios 0.5, 2, 0.1, 1 and 0.8: their geometric mean is 0.08^(1/5). Bytes: (8 + 24) / (32 + 40).
        await Assert.That(score.TimeScore).IsEqualTo(Math.Pow(0.08, 0.2)).Within(1e-9);
        await Assert.That(score.AllocationScore!.Value).IsEqualTo(32.0 / 72).Within(1e-9);
        await Assert.That(score.Cases).IsEqualTo(5);

        // A sub-nanosecond time counts as 1 ns, so a near-zero counterpart can't swamp the score.
        results["net10.0"].Cases[BenchmarkPair.CaseKey("SearchReference", "Trim_string", 8)] = Result(0.01);
        results["net10.0"].Cases[BenchmarkPair.CaseKey("SearchReference", "Trim_Stringlet", 8)] = Result(3);
        await Assert.That(TargetScore.Compute(catalog, results)["net10.0"].TimeScore).IsEqualTo(Math.Pow(0.08 * 3, 0.2)).Within(1e-9);
    }

    [Test]
    public async Task HistoryKeepsOneRowPerCommitAndTarget()
    {
        var history = new SummaryHistory();
        var day = new DateOnly(2026, 12, 23);
        history.Record(day, "aaa", "net8.0", new TargetScore(1.2, 0.5, 10));
        history.Record(day, "aaa", "net10.0", new TargetScore(1.0, 0.5, 10));
        history.Record(day, "aaa", "net8.0", new TargetScore(1.1, 0.5, 12)); // a second run of the same commit
        history.Record(day, "bbb", "net8.0", new TargetScore(0.9, 0.4, 12));
        await Assert.That(history.Entries.Select(e => (e.Commit, e.Target, e.TimeScore)).ToArray())
            .IsEquivalentTo(new[] { ("aaa", "net10.0", 1.0), ("aaa", "net8.0", 1.1), ("bbb", "net8.0", 0.9) });
    }

    [Test]
    public async Task HistoryIsSortedByNewestRuntimeThenOldestRun()
    {
        var (catalog, results) = Sample();
        var history = new SummaryHistory();
        history.Record(new DateOnly(2026, 12, 22), "aaa", "net48", new TargetScore(1.3, 0.5, 10));
        history.Record(new DateOnly(2026, 12, 22), "aaa", "net10.0", new TargetScore(1.0, 0.5, 10));
        history.Record(new DateOnly(2026, 12, 22), "aaa", "net8.0", new TargetScore(1.1, 0.5, 10));
        history.Record(new DateOnly(2026, 12, 24), "ccc", "net10.0", new TargetScore(0.8, 0.5, 10));
        history.Record(new DateOnly(2026, 12, 23), "bbb", "net10.0", new TargetScore(0.9, 0.5, 10));
        string page = PageRenderer.Render(catalog, new CoverageList(), results, history);

        string[] rows = page.Split('\n').Where(l => l.StartsWith("| 2026-12-", StringComparison.Ordinal)).ToArray();
        await Assert.That(rows.Select(r => r.Split('|')[2].Trim()).ToArray())
            .IsEquivalentTo(new[] { "`aaa`", "`bbb`", "`ccc`", "`aaa`", "`aaa`" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(rows.Select(r => r.Split('|')[3].Trim()).ToArray())
            .IsEquivalentTo(new[] { ".NET 10", ".NET 10", ".NET 10", ".NET 8", ".NET Framework 4.8" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task RendersRatiosFlagsAndMissingCells()
    {
        var (catalog, results) = Sample();
        var coverage = new CoverageList();
        coverage.Explanations["Stringlet.IndexOf"] = "Searches twice.";
        coverage.NotBenchmarked["Stringlet.Start"] = "reads a field";
        coverage.NotYetMeasured.Add("StringletBuilder");
        string page = PageRenderer.Render(catalog, coverage, results);
        string[] lines = page.Split('\n');

        await Assert.That(lines.Single(l => l.StartsWith("| `IndexOf`", StringComparison.Ordinal)))
            .IsEqualTo("| `IndexOf` | — | — | 0.50 · 2.00 [⚠](#slow-stringlet-indexof) |");
        await Assert.That(lines.Single(l => l.StartsWith("| `Left`", StringComparison.Ordinal))).IsEqualTo("| `Left` † | — | — | 0.10 · — 🚀 |");
        await Assert.That(lines.Single(l => l.StartsWith("| `Trim`", StringComparison.Ordinal))).IsEqualTo("| `Trim` | — | — | 1.00 · — +8 B [⚠](#slow-stringlet-trim) |");
        await Assert.That(lines.Single(l => l.StartsWith("| `EnumerateRunes`", StringComparison.Ordinal))).IsEqualTo("| `EnumerateRunes` | n/a | — | 0.80 · — ✅ |");
        await Assert.That(page).Contains("| 10.00 | 1.000 🚀 | 0.100 | 0.100 | 32 | 0 🚀 |"); // Left: twice as fast, no allocation where string allocates
        await Assert.That(page).Contains("| 20.00 | 16.00 ✅ | 0.100 | 0.100 | 40 | 24 ✅ |"); // EnumerateRunes: faster, fewer bytes
        await Assert.That(page).Contains("| 20.00 | 40.00 ⚠ | 0.100 | 0.100 | 0 | 0 |"); // IndexOf at 32: slower
        await Assert.That(page).Contains("| 10.00 | 10.00 | 0.100 | 0.100 | 0 | 8 ⚠ |"); // Trim: same time, more bytes
        await Assert.That(page).Contains("<a id=\"slow-stringlet-indexof\"></a>`IndexOf`: Searches twice.");
        await Assert.That(page).Contains("`Trim`: **Not yet explained.**");
        await Assert.That(page).Contains("- `Start`: reads a field");
        await Assert.That(page).Contains("- `StringletBuilder`");
        await Assert.That(page).Contains("**Machine:** Test CPU, 8 physical / 16 logical cores, Windows.");
        await Assert.That(PageRenderer.Render(catalog, coverage, results)).IsEqualTo(page);
    }

    [Test]
    [Arguments(0.123, "0.12")]
    [Arguments(12.34, "12.3")]
    [Arguments(123.4, "123")]
    public async Task FormatsRatios(double ratio, string text)
    {
        await Assert.That(PageRenderer.Ratio(ratio)).IsEqualTo(text);
    }

    /// <summary>The checked-in page is what the checked-in results render to (spec: "The reference page is generated").</summary>
    [Test]
    public async Task CheckedInPageMatchesTheResults()
    {
        RepoPaths paths = CoverageTests.Paths;
        string expected = PageRenderer.Render(BenchmarkCatalog.Load(paths), CoverageList.Load(paths), Commands.LoadResults(paths), SummaryHistory.Load(paths));
        string actual = (await File.ReadAllTextAsync(paths.ReferencePage)).Replace("\r\n", "\n", StringComparison.Ordinal);
        await Assert.That(actual).IsEqualTo(expected).Because("docs/benchmarks-reference.md is generated: run `dotnet run --project benchmarks/Stringlet.BenchmarkTools -- render`");
    }

    /// <summary>The checked-in results meet the ADR 0002 bar or explain why (spec: "Slower results need an explanation").</summary>
    [Test]
    public async Task CheckedInResultsAreExplained()
    {
        RepoPaths paths = CoverageTests.Paths;
        CheckReport report = Checker.Check(BenchmarkCatalog.Load(paths), CoverageList.Load(paths), Commands.LoadResults(paths));
        await Assert.That(report.Failures).IsEmpty();
    }
}
