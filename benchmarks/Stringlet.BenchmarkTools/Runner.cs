using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stringlets.BenchmarkTools;

/// <summary>Options for <c>run</c> (design D7).</summary>
internal sealed record RunOptions(Selection Selection, IReadOnlyList<string> Filters, IReadOnlyList<string> Targets, bool AllowDirty, bool Dry, bool AcceptMachine);

/// <summary>Runs the reference benchmarks one target after another, then merges, renders and checks (design D5, D7).</summary>
internal static class Runner
{
    /// <summary>The environment variable <c>ReferenceConfig</c> reads to use BenchmarkDotNet's Dry job (smoke runs).</summary>
    public const string DryVariable = "STRINGLET_BENCH_DRY";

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
    public static string Estimate(Selection selection, IReadOnlyList<string> targets, RunTimes times)
    {
        int cases = targets.Sum(t => selection.Pairs.Where(p => p.Targets.Contains(t)).Sum(p => Math.Max(1, p.Lengths.Count) * 2));
        TimeSpan time = TimeSpan.FromSeconds(times.Estimate(selection, targets));
        return $"{selection.Pairs.Count} pairs, {cases} cases over {targets.Count} target(s): about {(time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{Math.Max(1, (int)Math.Ceiling(time.TotalMinutes))} min")}.";
    }

    public static int Run(RepoPaths paths, RunOptions options, TextWriter output)
    {
        var git = new Git(paths.Root);
        IReadOnlyList<string> dirty = git.DirtyFiles("src/Stringlet");
        if (DirtyTreeError(dirty, options.AllowDirty) is string error)
        {
            output.WriteLine(error);
            return 1;
        }
        if (options.Selection.Pairs.Count == 0)
        {
            output.WriteLine("Nothing to run: no reference benchmark matches.");
            return 0;
        }
        string commit = git.Head();
        RunTimes times = RunTimes.Load(paths);
        output.WriteLine($"Running {Estimate(options.Selection, options.Targets, times)}");
        output.WriteLine($"Commit {commit}{(dirty.Count > 0 ? " (with uncommitted changes)" : "")}{(options.Dry ? "; Dry job, results not stored" : "")}.");

        int failures = 0;
        foreach (string target in options.Targets)
        {
            string artifacts = Path.Combine(paths.ArtifactsFolder, target);
            if (Directory.Exists(artifacts)) Directory.Delete(artifacts, recursive: true);
            output.WriteLine($"== {target}: {DateTime.Now:HH:mm} ==");
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = paths.Root, UseShellExecute = false };
            foreach (string a in (string[])["run", "-c", "Release", "-f", target, "--project", paths.BenchmarkProject, "--",
                "--anyCategories", "Reference", "--artifacts", artifacts, "--filter"]) start.ArgumentList.Add(a);
            foreach (string f in options.Filters) start.ArgumentList.Add(f);
            if (options.Dry) start.Environment[DryVariable] = "1";
            using (Process p = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start"))
            {
                p.WaitForExit();
                if (p.ExitCode != 0) { output.WriteLine($"{target}: BenchmarkDotNet exited with {p.ExitCode}."); failures++; }
            }
            if (options.Dry) continue;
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
                foreach (string s in run.Skipped) output.WriteLine($"{target}: skipped {s}");
                failures += run.Skipped.Count;
            }
            catch (InvalidOperationException e)
            {
                output.WriteLine($"{target}: {e.Message}");
                failures++;
            }
        }
        if (options.Dry) return failures == 0 ? 0 : 1;
        return Commands.Render(paths, output) + Commands.Check(paths, output, stale: false) + (failures == 0 ? 0 : 1) == 0 ? 0 : 1;
    }
}
