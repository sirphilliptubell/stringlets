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
}
