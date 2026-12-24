using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Stringlets.BenchmarkTools;

internal static class Program
{
    private const string Usage = """
        Stringlet benchmark reference tools (docs/benchmarks-reference.md).

          affected [--base <ref>]          list, per target, the members whose code (or code they reach)
                                           changed since <ref>, and their benchmarks; moved code and comments
                                           don't count (default: the oldest commit among the target's results)
          run (--affected [--base <ref>] | --all | --filter <glob>...)
              [--targets net48,net8.0,net10.0] [--allow-dirty] [--dry | --quick] [--accept-machine]
                                           run them per target, one at a time, then merge, render and check;
                                           --affected: only what changed on each target;
                                           --quick: short job, prints Stringlet/string ratios next to the stored
                                           ones and stores nothing, so it runs on uncommitted code too
          merge <results-folder> --target <tfm> [--accept-machine]
                                           fold BenchmarkDotNet *-report-full.json output into benchmarks/results,
                                           and the run times in its log into run-times.json
          render                           regenerate docs/benchmarks-reference.md
          summary [--backfill]             print each target's time and allocation scores; --backfill rebuilds
                                           benchmarks/results/summary-history.json from the results' git history
          check [--no-stale]               flagged members need explanations; warn on stale results
        """;

    public static int Main(string[] args)
    {
        try
        {
            RepoPaths paths = RepoPaths.Find();
            return args.FirstOrDefault() switch
            {
                "affected" => Commands.Affected(paths, Option(args, "--base"), Console.Out),
                "run" => Commands.Run(paths, args, Console.Out),
                "merge" when args.Length >= 2 => Commands.Merge(paths, args[1], Option(args, "--target") ?? throw new ArgumentException("merge needs --target <tfm>"), args.Contains("--accept-machine"), Console.Out),
                "render" => Commands.Render(paths, Console.Out),
                "summary" => Commands.Summary(paths, args.Contains("--backfill"), Console.Out),
                "check" => Commands.Check(paths, Console.Out, stale: !args.Contains("--no-stale")),
                _ => Help(),
            };
        }
        catch (ArgumentException e)
        {
            Console.Error.WriteLine(e.Message);
            return 2;
        }
        catch (InvalidOperationException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    private static int Help()
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }

    internal static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>The values after <paramref name="name"/> up to the next option.</summary>
    internal static List<string> Values(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        var values = new List<string>();
        if (i < 0) return values;
        for (int j = i + 1; j < args.Length && !args[j].StartsWith("--", StringComparison.Ordinal); j++) values.Add(args[j]);
        return values;
    }
}

/// <summary>The commands, callable from tests.</summary>
internal static class Commands
{
    public static IReadOnlyDictionary<string, ResultFile> LoadResults(RepoPaths paths) =>
        Targets.All.ToDictionary(t => t, t => ResultFile.Load(paths, t), StringComparer.Ordinal);

    public static int Affected(RepoPaths paths, string? baseRef, TextWriter output)
    {
        IReadOnlyList<KeyValuePair<string, Selection>> selections = Select(paths, BenchmarkCatalog.Load(paths), baseRef, Targets.All, output);
        foreach ((string target, Selection selection) in selections)
        {
            output.WriteLine();
            output.WriteLine($"{target}: " + (selection.Members.Count == 0 ? "no public member's code changed." : string.Join(", ", selection.Members)));
            foreach (BenchmarkPair p in selection.Pairs) output.WriteLine($"  {p.Class}.{p.BaselineMethod} / {p.StringletMethod}");
            if (selection.Pairs.Count > 0) output.WriteLine($"  Filter: --targets {target} --filter " + string.Join(' ', selection.Filters.Select(f => $"\"{f}\"")));
        }
        if (selections.Any(s => s.Value.Pairs.Count > 0))
        {
            output.WriteLine();
            output.WriteLine("Benchmarks: " + Runner.Estimate(selections, RunTimes.Load(paths)));
        }
        return 0;
    }

    /// <summary>What changed on each target since <paramref name="baseRef"/>, or since the oldest result stored for that target.</summary>
    private static KeyValuePair<string, Selection>[] Select(RepoPaths paths, BenchmarkCatalog catalog, string? baseRef, IReadOnlyList<string> targets, TextWriter output)
    {
        var graphs = new LibraryGraphs(paths);
        string? commit = baseRef is null ? null : new Git(paths.Root).Run("rev-parse", "--verify", baseRef + "^{commit}").Trim();
        var since = targets.Select(t => (Target: t, Commit: commit ?? BenchmarkTools.Affected.OldestStoredCommit(paths, ResultFile.Load(paths, t)))).ToArray();
        graphs.Load(since.Where(s => s.Commit is not null).Select(s => (s.Commit!, s.Target)));
        return since.Select(s =>
        {
            if (s.Commit is null)
            {
                output.WriteLine($"{s.Target}: no results are stored yet, so every reference benchmark is affected.");
                return KeyValuePair.Create(s.Target, Runner.FromGlobs(catalog, ["*"]));
            }
            output.WriteLine($"{s.Target}: comparing with {s.Commit}");
            return KeyValuePair.Create(s.Target, BenchmarkTools.Affected.Since(graphs, catalog, s.Commit, s.Target));
        }).ToArray();
    }

    /// <summary>What <c>run</c> measures: the affected benchmarks of each target, or the same benchmarks on all of them.</summary>
    internal static KeyValuePair<string, TargetPlan>[] Plan(RepoPaths paths, string[] args, TextWriter output)
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(paths);
        IReadOnlyList<string> targets = Targets.Parse(Program.Option(args, "--targets"));
        if (args.Contains("--affected"))
        {
            return Select(paths, catalog, Program.Option(args, "--base"), targets, output)
                .Select(s => KeyValuePair.Create(s.Key, new TargetPlan(s.Value, s.Value.Filters))).ToArray();
        }
        List<string> globs = args.Contains("--all") ? ["*"] : Program.Values(args, "--filter");
        if (globs.Count == 0) throw new ArgumentException("run needs --all, --affected or --filter <glob>...");
        return targets.Select(t => KeyValuePair.Create(t, new TargetPlan(Runner.FromGlobs(catalog, globs), globs))).ToArray();
    }

    public static int Run(RepoPaths paths, string[] args, TextWriter output)
    {
        var options = new RunOptions(Plan(paths, args, output),
            args.Contains("--allow-dirty"), args.Contains("--dry"), args.Contains("--accept-machine"), args.Contains("--quick"));
        if (options.Dry && options.Quick) throw new ArgumentException("run takes --dry or --quick, not both.");
        return Runner.Run(paths, options, output);
    }

    public static int Merge(RepoPaths paths, string folder, string target, bool acceptMachine, TextWriter output)
    {
        if (!Targets.All.Contains(target)) throw new ArgumentException($"Unknown target '{target}'.");
        var git = new Git(paths.Root);
        MeasuredRun run = ResultMerger.Read(folder);
        ResultFile file = ResultFile.Load(paths, target);
        int merged = ResultMerger.Merge(file, run, git.Head(), git.DirtyFiles("src/Stringlet").Count > 0, DateOnly.FromDateTime(DateTime.Now), acceptMachine);
        file.Save(paths);
        output.WriteLine($"Merged {merged} cases into {target}.json.");
        RecordScore(paths, target, git.Head(), DateOnly.FromDateTime(DateTime.Now), output);
        // The run's log sits next to (or in) the results folder BenchmarkDotNet wrote.
        string full = Path.GetFullPath(folder);
        Dictionary<string, ClassRunTime> measured = RunTimes.ReadArtifacts(full, DateOnly.FromDateTime(DateTime.Now));
        if (measured.Count == 0 && Path.GetDirectoryName(full) is string parent) measured = RunTimes.ReadArtifacts(parent, DateOnly.FromDateTime(DateTime.Now));
        if (measured.Count > 0)
        {
            RunTimes times = RunTimes.Load(paths);
            times.Merge(target, measured);
            times.Save(paths);
            output.WriteLine($"Recorded run times for {measured.Count} class(es).");
        }
        foreach (string s in run.Skipped) output.WriteLine("Skipped " + s);
        return run.Skipped.Count == 0 ? 0 : 1;
    }

    public static int Render(RepoPaths paths, TextWriter output)
    {
        string page = PageRenderer.Render(BenchmarkCatalog.Load(paths), CoverageList.Load(paths), LoadResults(paths), SummaryHistory.Load(paths));
        File.WriteAllText(paths.ReferencePage, page);
        output.WriteLine($"Wrote {Path.GetRelativePath(paths.Root, paths.ReferencePage)}.");
        return 0;
    }

    /// <summary>After a merge: appends the target's scores to summary-history.json and prints them.</summary>
    public static void RecordScore(RepoPaths paths, string target, string commit, DateOnly date, TextWriter output)
    {
        if (!TargetScore.Compute(BenchmarkCatalog.Load(paths), LoadResults(paths)).TryGetValue(target, out TargetScore? score)) return;
        SummaryHistory history = SummaryHistory.Load(paths);
        history.Record(date, commit, target, score);
        history.Save(paths);
        output.WriteLine($"{target} scores: time {score.TimeScore.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}, allocation {(score.AllocationScore is double a ? a.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) : "n/a")} over {score.Cases} cases.");
    }

    public static int Summary(RepoPaths paths, bool backfill, TextWriter output)
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(paths);
        if (backfill)
        {
            SummaryHistory history = SummaryHistory.Backfill(paths, catalog);
            history.Save(paths);
            output.WriteLine($"Wrote {history.Entries.Count} entries to {Path.GetRelativePath(paths.Root, SummaryHistory.FilePath(paths))}.");
        }
        foreach ((string target, TargetScore score) in TargetScore.Compute(catalog, LoadResults(paths)).OrderBy(kv => Array.IndexOf(Targets.All, kv.Key)))
            output.WriteLine($"{target}: time {score.TimeScore.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}, allocation {(score.AllocationScore is double a ? a.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) : "n/a")} over {score.Cases} cases");
        return 0;
    }

    public static int Check(RepoPaths paths, TextWriter output, bool stale)
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(paths);
        IReadOnlyDictionary<string, ResultFile> results = LoadResults(paths);
        IReadOnlyCollection<string>? staleMembers = stale
            ? BenchmarkTools.Affected.Stale(new LibraryGraphs(paths), catalog, results).Select(kv => $"{kv.Key} ({string.Join(", ", kv.Value)})").ToArray() : null;
        CheckReport report = Checker.Check(catalog, CoverageList.Load(paths), results, staleMembers);
        foreach (string w in report.Warnings) output.WriteLine("warning: " + w);
        foreach (string f in report.Failures) output.WriteLine("error: " + f);
        output.WriteLine(report.Failures.Count == 0 ? $"check: OK ({report.Warnings.Count} warning(s))." : $"check: {report.Failures.Count} problem(s).");
        return report.Failures.Count == 0 ? 0 : 1;
    }
}
