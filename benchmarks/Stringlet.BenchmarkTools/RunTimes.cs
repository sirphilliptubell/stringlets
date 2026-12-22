using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Stringlets.BenchmarkTools;

/// <summary>How long one benchmark class took on one target in its latest run.</summary>
internal sealed record ClassRunTime(double Seconds, int Cases, DateOnly Date)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public double SecondsPerCase => Cases == 0 ? 0 : Seconds / Cases;
}

/// <summary>
/// Measured run times per target and benchmark class (<c>benchmarks/results/run-times.json</c>), read from
/// BenchmarkDotNet's log after each run and used for the estimate printed before the next one.
/// </summary>
internal sealed class RunTimes
{
    /// <summary>Seconds per case for a class with no measured time (the first full run averaged about 15).</summary>
    public const double DefaultSecondsPerCase = 15;

    /// <summary>Seconds per target for building and starting BenchmarkDotNet.</summary>
    public const double SecondsPerTarget = 60;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public SortedDictionary<string, SortedDictionary<string, ClassRunTime>> Targets { get; init; } = new(StringComparer.Ordinal);

    public static string FilePath(RepoPaths paths) => Path.Combine(paths.ResultsFolder, "run-times.json");

    public static RunTimes Load(RepoPaths paths)
    {
        string file = FilePath(paths);
        if (!File.Exists(file)) return new RunTimes();
        RunTimes read = JsonSerializer.Deserialize<RunTimes>(File.ReadAllText(file), Options) ?? new RunTimes();
        var times = new RunTimes();
        foreach ((string target, SortedDictionary<string, ClassRunTime> classes) in read.Targets)
            times.Targets[target] = new SortedDictionary<string, ClassRunTime>(classes, StringComparer.Ordinal);
        return times;
    }

    public void Save(RepoPaths paths)
    {
        Directory.CreateDirectory(paths.ResultsFolder);
        File.WriteAllText(FilePath(paths), JsonSerializer.Serialize(this, Options).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
    }

    /// <summary>Stores the classes a run measured, replacing their earlier times; other classes keep theirs.</summary>
    public void Merge(string target, IReadOnlyDictionary<string, ClassRunTime> measured)
    {
        if (!Targets.TryGetValue(target, out SortedDictionary<string, ClassRunTime>? classes))
            Targets[target] = classes = new SortedDictionary<string, ClassRunTime>(StringComparer.Ordinal);
        foreach ((string cls, ClassRunTime time) in measured) classes[cls] = time;
    }

    public double SecondsPerCase(string target, string cls) =>
        Targets.TryGetValue(target, out SortedDictionary<string, ClassRunTime>? classes) && classes.TryGetValue(cls, out ClassRunTime? t) && t.Cases > 0
            ? t.SecondsPerCase : DefaultSecondsPerCase;

    /// <summary>Seconds a selection takes on the given targets, from the measured time per case of each pair's class.</summary>
    public double Estimate(Selection selection, IReadOnlyList<string> targets)
    {
        double seconds = targets.Count * SecondsPerTarget;
        foreach (string target in targets)
        foreach (BenchmarkPair p in selection.Pairs)
        {
            if (!p.Targets.Contains(target)) continue;
            seconds += 2 * Math.Max(1, p.Lengths.Count) * SecondsPerCase(target, p.Class);
        }
        return seconds;
    }

    private static readonly Regex ExportLine = new(@"\.Reference\.(?<class>\w+)-report-full\.json\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex RunTimeLine = new(@"^Run time: .*\((?<sec>[\d.]+) sec\), executed benchmarks: (?<n>\d+)", RegexOptions.CultureInvariant);

    /// <summary>
    /// Reads each class's run time from a BenchmarkDotNet log: a class's report is exported, then its
    /// "Run time: … (N sec), executed benchmarks: M" line follows.
    /// </summary>
    public static Dictionary<string, ClassRunTime> ReadLog(IEnumerable<string> lines, DateOnly date)
    {
        var times = new Dictionary<string, ClassRunTime>(StringComparer.Ordinal);
        string? cls = null;
        foreach (string line in lines)
        {
            if (ExportLine.Match(line) is { Success: true } e) cls = e.Groups["class"].Value;
            else if (cls is not null && RunTimeLine.Match(line) is { Success: true } r)
            {
                times[cls] = new ClassRunTime(Math.Round(double.Parse(r.Groups["sec"].Value, System.Globalization.CultureInfo.InvariantCulture), 1),
                    int.Parse(r.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture), date);
                cls = null;
            }
        }
        return times;
    }

    /// <summary>Reads the BenchmarkDotNet log a run left in its artifacts folder; empty if there is none.</summary>
    public static Dictionary<string, ClassRunTime> ReadArtifacts(string artifactsFolder, DateOnly date)
    {
        if (!Directory.Exists(artifactsFolder)) return new Dictionary<string, ClassRunTime>(StringComparer.Ordinal);
        string? log = Directory.GetFiles(artifactsFolder, "*.log").OrderBy(File.GetLastWriteTimeUtc).LastOrDefault(); // BenchmarkRun-*.log, or <Class>-*.log for one class
        return log is null ? new Dictionary<string, ClassRunTime>(StringComparer.Ordinal) : ReadLog(File.ReadLines(log), date);
    }
}
