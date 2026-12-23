using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>Reading BenchmarkDotNet's full JSON and merging it per case (design D6, spec: "Results are stored per case
/// with provenance"). The fixture is a trimmed real report of <c>StringletSliceReference.Left_*</c>.</summary>
public class ResultMergerTests
{
    private static string FixtureFolder => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private static readonly DateOnly Day = new(2026, 12, 22);

    [Test]
    public async Task ReadsEveryCaseWithMachineAndRuntime()
    {
        MeasuredRun run = ResultMerger.Read(FixtureFolder);
        await Assert.That(run.Cases.Count).IsEqualTo(6);
        await Assert.That(run.Cases.ContainsKey("StringletSliceReference.Left_Stringlet|Length=256")).IsTrue();
        await Assert.That(run.Runtime).IsEqualTo(".NET 10.0.16");
        await Assert.That(run.Machine.LogicalCores).IsGreaterThan(0);
        await Assert.That(run.Skipped).IsEmpty();
    }

    [Test]
    public async Task ReplacesOnlyTheMeasuredCases()
    {
        MeasuredRun run = ResultMerger.Read(FixtureFolder);
        var untouched = new CaseResult(5, 0.1, 0, ".NET 10.0.0", "2026-01-01", "old", false);
        var file = new ResultFile { Target = "net10.0", Machine = run.Machine };
        file.Cases["StringletSearchReference.IndexOf_Stringlet|Length=8"] = untouched;
        file.Cases["StringletSliceReference.Left_Stringlet|Length=8"] = untouched;

        int merged = ResultMerger.Merge(file, run, "abc123", dirty: false, Day, acceptMachine: false);

        await Assert.That(merged).IsEqualTo(6);
        await Assert.That(file.Cases.Count).IsEqualTo(7);
        await Assert.That(file.Cases["StringletSearchReference.IndexOf_Stringlet|Length=8"]).IsEqualTo(untouched);
        CaseResult left = file.Cases["StringletSliceReference.Left_Stringlet|Length=8"];
        await Assert.That(left.Commit).IsEqualTo("abc123");
        await Assert.That(left.Date).IsEqualTo("2026-12-22");
        await Assert.That(left.MeanNs).IsNotEqualTo(5.0);
    }

    [Test]
    public async Task MarksDirtyRuns()
    {
        var file = new ResultFile { Target = "net10.0" };
        ResultMerger.Merge(file, ResultMerger.Read(FixtureFolder), "abc123", dirty: true, Day, acceptMachine: false);
        await Assert.That(file.Cases.Values.All(c => c.Dirty)).IsTrue();
    }

    [Test]
    public async Task RefusesAnotherMachineUnlessAccepted()
    {
        MeasuredRun run = ResultMerger.Read(FixtureFolder);
        var other = new Machine("Some Other CPU", 4, 4, "Linux");
        var file = new ResultFile { Target = "net10.0", Machine = other };
        await Assert.That(() => ResultMerger.Merge(file, run, "abc", false, Day, acceptMachine: false)).Throws<InvalidOperationException>();
        await Assert.That(file.Cases).IsEmpty();

        ResultMerger.Merge(file, run, "abc", false, Day, acceptMachine: true);
        await Assert.That(file.Machine).IsEqualTo(run.Machine);
    }

    [Test]
    public async Task RejectsOtherJobsAndSkipsFailedBenchmarks()
    {
        string json = await File.ReadAllTextAsync(Path.Combine(FixtureFolder, "left-report-full.json"));
        string dry = Path.Combine(Path.GetTempPath(), "stringlet-merge-dry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dry);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dry, "x-report-full.json"), json.Replace(": Reference(", ": Dry(", StringComparison.Ordinal));
            await Assert.That(() => ResultMerger.Read(dry)).Throws<InvalidOperationException>();

            int at = json.IndexOf("\"Statistics\"", StringComparison.Ordinal);
            await File.WriteAllTextAsync(Path.Combine(dry, "x-report-full.json"), json.Substring(0, at) + "\"NoStatistics\"" + json.Substring(at + "\"Statistics\"".Length));
            MeasuredRun run = ResultMerger.Read(dry);
            await Assert.That(run.Cases.Count).IsEqualTo(5);
            await Assert.That(run.Skipped.Count).IsEqualTo(1);
        }
        finally
        {
            Directory.Delete(dry, recursive: true);
        }
    }

    [Test]
    public async Task QuickRunsAreReadOnlyAsQuickAndPrintedAgainstTheStoredRatios()
    {
        string json = await File.ReadAllTextAsync(Path.Combine(FixtureFolder, "left-report-full.json"));
        string folder = Path.Combine(Path.GetTempPath(), "stringlet-merge-quick-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "x-report-full.json"), json.Replace(": Reference(", ": Quick(", StringComparison.Ordinal));
            await Assert.That(() => ResultMerger.Read(folder)).Throws<InvalidOperationException>();
            MeasuredRun quick = ResultMerger.Read(folder, ResultMerger.QuickJobId);
            await Assert.That(quick.Cases.Count).IsEqualTo(6);
            await Assert.That(() => ResultMerger.Read(FixtureFolder, ResultMerger.QuickJobId)).Throws<InvalidOperationException>();

            var stored = new ResultFile { Target = "net10.0" };
            ResultMerger.Merge(stored, ResultMerger.Read(FixtureFolder), "abc", false, Day, acceptMachine: true);
            Selection left = Runner.FromGlobs(BenchmarkCatalog.Load(CoverageTests.Paths), ["*.StringletSliceReference.Left_*"]);
            string[] table = Runner.QuickTable(left, "net10.0", quick, stored).ToArray();
            await Assert.That(table.Length).IsEqualTo(2 + 3);
            string row = table.Single(l => l.Contains("Length=256", StringComparison.Ordinal));
            await Assert.That(row).StartsWith("  Left Length=256");
            await Assert.That(row.Contains("level", StringComparison.Ordinal) || row.Contains("faster", StringComparison.Ordinal) || row.Contains("flagged", StringComparison.Ordinal)).IsTrue();
            // The fixture is both the quick run and the stored run here, so the two ratios agree.
            string[] cells = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            await Assert.That(cells[^2]).IsEqualTo(cells[^3]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
