using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stringlets.BenchmarkTools;

/// <summary>What <c>run</c> measures on one target: the pairs, and the BenchmarkDotNet globs that select them.</summary>
internal sealed record TargetPlan(Selection Selection, IReadOnlyList<string> Filters);

/// <summary>Options for <c>run</c> (design D7), with a plan per target, in the order they run.</summary>
internal sealed record RunOptions(IReadOnlyList<KeyValuePair<string, TargetPlan>> Plans, bool AllowDirty, bool Dry, bool AcceptMachine, bool Quick = false);

/// <summary>Runs the reference benchmarks one target after another, then merges, renders and checks (design D5, D7).</summary>
internal static class Runner
{
    /// <summary>The environment variable <c>ReferenceConfig</c> reads to use BenchmarkDotNet's Dry job (smoke runs).</summary>
    public const string DryVariable = "STRINGLET_BENCH_DRY";

    /// <summary>The environment variable <c>ReferenceConfig</c> reads to use the Quick job (unstored, short).</summary>
    public const string QuickVariable = "STRINGLET_BENCH_QUICK";

    /// <summary>Refuses to measure uncommitted library code unless allowed (spec: "Runs measure committed code").</summary>
    public static string? DirtyTreeError(IReadOnlyList<string> dirtyFiles, bool allowDirty) =>
        dirtyFiles.Count == 0 || allowDirty ? null
        : "src/Stringlet has uncommitted changes, so results would be stamped with a commit that does not hold the code measured:\n  "
          + string.Join("\n  ", dirtyFiles) + "\nCommit them first, or pass --allow-dirty to store results marked as dirty.";

    /// <summary>Pairs whose methods a BenchmarkDotNet glob matches (<c>*</c> matches anything, as in <c>--filter</c>).</summary>
    public static Selection FromGlobs(BenchmarkCatalog catalog, IEnumerable<string> globs)
    {
        Regex[] patterns = globs.Select(g => new Regex("^" + Regex.Escape(g).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal) + "$", RegexOptions.CultureInvariant)).ToArray();
        bool Match(BenchmarkPair p, string method) => patterns.Any(r => r.IsMatch($"Stringlets.Benchmarks.Reference.{p.Class}.{method}"));
        BenchmarkPair[] pairs = catalog.Pairs.Where(p => Match(p, p.BaselineMethod) || Match(p, p.StringletMethod)).ToArray();
        return new Selection(pairs.Select(FlagRule.MemberKey).Distinct(StringComparer.Ordinal).ToArray(), pairs);
    }

    /// <summary>The line printed before a run: pairs, cases and the time the recorded run times predict.</summary>
    public static string Estimate(Selection selection, IReadOnlyList<string> targets, RunTimes times) =>
        Estimate(targets.Select(t => KeyValuePair.Create(t, selection)).ToArray(), times);

    /// <summary>The same for a selection of its own per target; a target with nothing selected costs nothing.</summary>
    public static string Estimate(IEnumerable<KeyValuePair<string, Selection>> selections, RunTimes times)
    {
        KeyValuePair<string, Selection>[] measured = selections.Where(s => s.Value.Pairs.Any(p => p.Targets.Contains(s.Key))).ToArray();
        int pairs = measured.SelectMany(s => s.Value.Pairs).Select(p => (p.Class, p.StringletMethod)).Distinct().Count();
        int cases = measured.Sum(s => s.Value.Pairs.Where(p => p.Targets.Contains(s.Key)).Sum(p => Math.Max(1, p.Lengths.Count) * 2));
        TimeSpan time = TimeSpan.FromSeconds(measured.Sum(s => times.Estimate(s.Value, [s.Key])));
        return $"{pairs} pairs, {cases} cases over {measured.Length} target(s): about {(time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{Math.Max(1, (int)Math.Ceiling(time.TotalMinutes))} min")}.";
    }

    /// <summary>
    /// The table <c>run --quick</c> prints per target: each case's Stringlet and counterpart means, their ratio, the flag
    /// rule's verdict on this quick measurement, and the ratio stored from the last reference run, if any.
    /// </summary>
    public static IEnumerable<string> QuickTable(Selection selection, string target, MeasuredRun run, ResultFile stored)
    {
        yield return $"{target} (Quick job; compare the ratios, not the times, with the stored run):";
        yield return $"  {"case",-48} {"Stringlet",11} {"string",11} {"ratio",6} {"stored",6}  verdict";
        foreach (BenchmarkPair pair in selection.Pairs.Where(p => p.Targets.Contains(target)))
        {
            foreach (var (baselineKey, stringletKey) in pair.CaseKeys(Side.Baseline).Zip(pair.CaseKeys(Side.Stringlet)))
            {
                if (!run.Cases.TryGetValue(baselineKey, out var b) || !run.Cases.TryGetValue(stringletKey, out var s)) continue;
                var baseline = new CaseResult(b.Mean, b.Error, b.Allocated, run.Runtime, "", "", false);
                var stringlet = new CaseResult(s.Mean, s.Error, s.Allocated, run.Runtime, "", "", false);
                string length = stringletKey.Contains('|', StringComparison.Ordinal) ? " " + stringletKey[(stringletKey.IndexOf('|', StringComparison.Ordinal) + 1)..] : "";
                string storedRatio = stored.Cases.TryGetValue(baselineKey, out CaseResult? sb) && stored.Cases.TryGetValue(stringletKey, out CaseResult? ss) && sb.MeanNs > 0
                    ? (ss.MeanNs / sb.MeanNs).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "-";
                long extra = stringlet.AllocatedBytes - baseline.AllocatedBytes;
                string verdict = FlagRule.IsSlower(baseline, stringlet) || extra > 0
                    ? "flagged" + (extra > 0 ? $" (+{extra} B)" : "")
                    : FlagRule.IsSlower(stringlet, baseline) ? "faster" : "level";
                yield return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"  {pair.Title + length,-48} {stringlet.MeanNs,9:0.0}ns {baseline.MeanNs,9:0.0}ns {(baseline.MeanNs > 0 ? stringlet.MeanNs / baseline.MeanNs : double.NaN),6:0.00} {storedRatio,6}  {verdict}");
            }
        }
    }

    public static int Run(RepoPaths paths, RunOptions options, TextWriter output)
    {
        var git = new Git(paths.Root);
        IReadOnlyList<string> dirty = git.DirtyFiles("src/Stringlet");
        // A quick run stores nothing, so it may measure uncommitted code: that is what it is for.
        if (DirtyTreeError(dirty, options.AllowDirty || options.Quick) is string error)
        {
            output.WriteLine(error);
            return 1;
        }
        if (options.Plans.All(p => p.Value.Selection.Pairs.Count == 0))
        {
            output.WriteLine("Nothing to run: no reference benchmark matches.");
            return 0;
        }
        string commit = git.Head();
        RunTimes times = RunTimes.Load(paths);
        output.WriteLine($"Running {Estimate(options.Plans.Select(p => KeyValuePair.Create(p.Key, p.Value.Selection)), times)}");
        output.WriteLine($"Commit {commit}{(dirty.Count > 0 ? " (with uncommitted changes)" : "")}{(options.Dry ? "; Dry job, results not stored" : options.Quick ? "; Quick job, results printed, not stored" : "")}.");

        int failures = 0;
        foreach ((string target, TargetPlan plan) in options.Plans)
        {
            if (plan.Selection.Pairs.Count == 0)
            {
                output.WriteLine($"== {target}: nothing to measure ==");
                continue;
            }
            string artifacts = Path.Combine(paths.ArtifactsFolder, target);
            if (Directory.Exists(artifacts)) Directory.Delete(artifacts, recursive: true);
            output.WriteLine($"== {target}: {DateTime.Now:HH:mm} ==");
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = paths.Root, UseShellExecute = false };
            foreach (string a in (string[])["run", "-c", "Release", "-f", target, "--project", paths.BenchmarkProject, "--",
                "--anyCategories", "Reference", "--artifacts", artifacts, "--filter"]) start.ArgumentList.Add(a);
            foreach (string f in plan.Filters) start.ArgumentList.Add(f);
            if (options.Dry) start.Environment[DryVariable] = "1";
            else if (options.Quick) start.Environment[QuickVariable] = "1";
            using (Process p = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start"))
            {
                p.WaitForExit();
                if (p.ExitCode != 0) { output.WriteLine($"{target}: BenchmarkDotNet exited with {p.ExitCode}."); failures++; }
            }
            if (options.Dry) continue;
            if (options.Quick)
            {
                try
                {
                    MeasuredRun quick = ResultMerger.Read(Path.Combine(artifacts, "results"), ResultMerger.QuickJobId);
                    foreach (string line in QuickTable(plan.Selection, target, quick, ResultFile.Load(paths, target))) output.WriteLine(line);
                    foreach (string s in quick.Skipped) output.WriteLine($"{target}: skipped {s}");
                    failures += quick.Skipped.Count;
                }
                catch (InvalidOperationException e)
                {
                    output.WriteLine($"{target}: {e.Message}");
                    failures++;
                }
                continue;
            }
            DateOnly today = DateOnly.FromDateTime(DateTime.Now);
            Dictionary<string, ClassRunTime> measured = RunTimes.ReadArtifacts(artifacts, today);
            if (measured.Count > 0)
            {
                times.Merge(target, measured);
                times.Save(paths);
                output.WriteLine($"{target}: recorded run times for {measured.Count} class(es): {TimeSpan.FromSeconds(measured.Values.Sum(t => t.Seconds)):h\\:mm\\:ss}.");
            }
            try
            {
                MeasuredRun run = ResultMerger.Read(Path.Combine(artifacts, "results"));
                ResultFile file = ResultFile.Load(paths, target);
                int merged = ResultMerger.Merge(file, run, commit, dirty.Count > 0, today, options.AcceptMachine);
                file.Save(paths);
                output.WriteLine($"{target}: merged {merged} cases into {Path.GetRelativePath(paths.Root, paths.ResultFile(target))}.");
                Commands.RecordScore(paths, target, commit, today, output);
                foreach (string s in run.Skipped) output.WriteLine($"{target}: skipped {s}");
                failures += run.Skipped.Count;
            }
            catch (InvalidOperationException e)
            {
                output.WriteLine($"{target}: {e.Message}");
                failures++;
            }
        }
        if (options.Dry || options.Quick) return failures == 0 ? 0 : 1;
        return Commands.Render(paths, output) + Commands.Check(paths, output, stale: false) + (failures == 0 ? 0 : 1) == 0 ? 0 : 1;
    }
}
