using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Stringlets.BenchmarkTools;

/// <summary>
/// One target's overall standing against the BCL, for watching the trend between runs: lower is better for both.
/// </summary>
/// <param name="TimeScore">
/// The geometric mean of every case's Stringlet/counterpart time ratio. A geometric mean, because ratios multiply:
/// one case twice as slow and one twice as fast average to 1.00. Times under 1 ns count as 1 ns, since
/// BenchmarkDotNet can't resolve them and a near-zero counterpart would otherwise swamp the score.
/// </param>
/// <param name="AllocationScore">
/// Bytes Stringlet allocates across all cases, divided by the bytes the counterparts allocate. Null when the
/// counterparts allocate nothing.
/// </param>
/// <param name="Cases">The number of cases the scores cover. Scores with different counts compare less well.</param>
internal sealed record TargetScore(double TimeScore, double? AllocationScore, int Cases)
{
    public const double TimeFloorNs = 1.0;

    public static IReadOnlyDictionary<string, TargetScore> Compute(BenchmarkCatalog catalog, IReadOnlyDictionary<string, ResultFile> results)
    {
        var scores = new Dictionary<string, TargetScore>(StringComparer.Ordinal);
        foreach (IGrouping<string, PairCase> target in FlagRule.Cases(catalog, results).GroupBy(c => c.Target, StringComparer.Ordinal))
        {
            double logSum = 0;
            long stringletBytes = 0, baselineBytes = 0;
            int count = 0;
            foreach (PairCase c in target)
            {
                logSum += Math.Log(Math.Max(c.Stringlet.MeanNs, TimeFloorNs) / Math.Max(c.Baseline.MeanNs, TimeFloorNs));
                stringletBytes += c.Stringlet.AllocatedBytes;
                baselineBytes += c.Baseline.AllocatedBytes;
                count++;
            }
            if (count == 0) continue;
            scores[target.Key] = new TargetScore(Math.Exp(logSum / count), baselineBytes == 0 ? null : (double)stringletBytes / baselineBytes, count);
        }
        return scores;
    }
}

/// <summary>One row of <c>benchmarks/results/summary-history.json</c>: a target's scores after a run was merged.</summary>
internal sealed record SummaryEntry(DateOnly Date, string Commit, string Target, double TimeScore, double? AllocationScore, int Cases);

/// <summary>
/// The scores after each merged run (<c>benchmarks/results/summary-history.json</c>), oldest first, so the reference
/// page can show whether they trend down.
/// </summary>
internal sealed class SummaryHistory
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public List<SummaryEntry> Entries { get; init; } = [];

    public static string FilePath(RepoPaths paths) => Path.Combine(paths.ResultsFolder, "summary-history.json");

    public static SummaryHistory Load(RepoPaths paths)
    {
        string file = FilePath(paths);
        return File.Exists(file) ? JsonSerializer.Deserialize<SummaryHistory>(File.ReadAllText(file), Options) ?? new SummaryHistory() : new SummaryHistory();
    }

    public void Save(RepoPaths paths)
    {
        Directory.CreateDirectory(paths.ResultsFolder);
        File.WriteAllText(FilePath(paths), JsonSerializer.Serialize(this, Options).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
    }

    /// <summary>
    /// Records <paramref name="target"/>'s current score. A later record for the same commit replaces the earlier
    /// one, so several runs of one commit (one per filter, say) leave one row.
    /// </summary>
    public void Record(DateOnly date, string commit, string target, TargetScore score)
    {
        Entries.RemoveAll(e => e.Commit == commit && e.Target == target);
        Entries.Add(new SummaryEntry(date, commit, target, Math.Round(score.TimeScore, 4), score.AllocationScore is double a ? Math.Round(a, 4) : null, score.Cases));
    }

    /// <summary>
    /// Rebuilds the history from every commit that changed the stored results, scoring each with the current
    /// catalog (benchmarks renamed or removed since are left out).
    /// </summary>
    public static SummaryHistory Backfill(RepoPaths paths, BenchmarkCatalog catalog)
    {
        var git = new Git(paths.Root);
        var history = new SummaryHistory();
        string[] commits = git.Run("log", "--reverse", "--format=%H %as", "--", "benchmarks/results")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in commits)
        {
            string[] parts = line.Trim().Split(' ');
            var results = new Dictionary<string, ResultFile>(StringComparer.Ordinal);
            foreach (string target in Targets.All)
            {
                string json;
                try { json = git.Run("show", $"{parts[0]}:benchmarks/results/{target}.json"); }
                catch (InvalidOperationException) { continue; } // not stored yet at that commit
                results[target] = ResultFile.Parse(json);
            }
            foreach ((string target, TargetScore score) in TargetScore.Compute(catalog, results))
            {
                SummaryEntry? last = history.Entries.LastOrDefault(e => e.Target == target);
                // A commit that didn't change this target's scores adds no row.
                if (last is not null && last.Cases == score.Cases && Math.Abs(last.TimeScore - Math.Round(score.TimeScore, 4)) < 1e-9
                    && last.AllocationScore == (score.AllocationScore is double a ? Math.Round(a, 4) : null)) continue;
                history.Record(DateOnly.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), parts[0], target, score);
            }
        }
        return history;
    }
}
