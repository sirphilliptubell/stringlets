using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Stringlets.BenchmarkTools;

/// <summary>The machine a result file's cases were measured on (design D6). Clock speed is left out: it varies by run.</summary>
internal sealed record Machine(
    [property: JsonPropertyName("processor")] string Processor,
    [property: JsonPropertyName("physicalCores")] int PhysicalCores,
    [property: JsonPropertyName("logicalCores")] int LogicalCores,
    [property: JsonPropertyName("os")] string Os)
{
    /// <summary>Same hardware: the OS version is recorded but may change with updates.</summary>
    public bool SameHardware(Machine other) =>
        Processor == other.Processor && PhysicalCores == other.PhysicalCores && LogicalCores == other.LogicalCores;

    public override string ToString() => $"{Processor}, {PhysicalCores} physical / {LogicalCores} logical cores, {Os}";
}

/// <summary>One benchmark case's measurement and provenance (spec: "Results are stored per case with provenance").</summary>
internal sealed record CaseResult(
    [property: JsonPropertyName("meanNs")] double MeanNs,
    [property: JsonPropertyName("errorNs")] double ErrorNs,
    [property: JsonPropertyName("allocatedBytes")] long AllocatedBytes,
    [property: JsonPropertyName("runtime")] string Runtime,
    [property: JsonPropertyName("date")] string Date,
    [property: JsonPropertyName("commit")] string Commit,
    [property: JsonPropertyName("dirty")] bool Dirty);

/// <summary><c>benchmarks/results/&lt;tfm&gt;.json</c>: every stored case for one target, keyed and sorted by case.</summary>
internal sealed class ResultFile
{
    [JsonPropertyName("target")]
    public string Target { get; set; } = "";

    [JsonPropertyName("machine")]
    public Machine? Machine { get; set; }

    [JsonPropertyName("cases")]
    public SortedDictionary<string, CaseResult> Cases { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static ResultFile Load(RepoPaths paths, string target)
    {
        string file = paths.ResultFile(target);
        if (!File.Exists(file)) return new ResultFile { Target = target };
        ResultFile result = Parse(File.ReadAllText(file));
        result.Target = target;
        return result;
    }

    /// <summary>Reads a result file's JSON (for example, an earlier commit's, from git).</summary>
    public static ResultFile Parse(string json)
    {
        ResultFile result = JsonSerializer.Deserialize<ResultFile>(json, Options) ?? new ResultFile();
        result.Cases = new SortedDictionary<string, CaseResult>(result.Cases, StringComparer.Ordinal);
        return result;
    }

    public void Save(RepoPaths paths)
    {
        Directory.CreateDirectory(paths.ResultsFolder);
        File.WriteAllText(paths.ResultFile(Target), JsonSerializer.Serialize(this, Options).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
    }
}

/// <summary>What a run measured, read from BenchmarkDotNet's full JSON reports.</summary>
internal sealed record MeasuredRun(Machine Machine, string Runtime, IReadOnlyDictionary<string, (double Mean, double Error, long Allocated)> Cases, IReadOnlyList<string> Skipped);

/// <summary>Reads BenchmarkDotNet output and folds it into a result file, replacing only the cases measured (design D6).</summary>
internal static class ResultMerger
{
    /// <summary>The job id <c>ReferenceConfig</c> gives its job; other jobs (Dry, ShortRun) are never stored.</summary>
    public const string ReferenceJobId = "Reference";

    /// <summary>The job id of <c>run --quick</c>, whose results are only printed.</summary>
    public const string QuickJobId = "Quick";

    public static MeasuredRun Read(string resultsFolder, string jobId = ReferenceJobId)
    {
        string[] reports = Directory.Exists(resultsFolder)
            ? Directory.GetFiles(resultsFolder, "*-report-full.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray()
            : [];
        if (reports.Length == 0) throw new InvalidOperationException($"No BenchmarkDotNet *-report-full.json under {resultsFolder}.");

        Machine? machine = null;
        string runtime = "";
        var cases = new SortedDictionary<string, (double, double, long)>(StringComparer.Ordinal);
        var skipped = new List<string>();
        foreach (string report in reports)
        {
            JsonNode root = JsonNode.Parse(File.ReadAllText(report)) ?? throw new InvalidOperationException("Empty report " + report);
            JsonNode host = root["HostEnvironmentInfo"] ?? throw new InvalidOperationException("No HostEnvironmentInfo in " + report);
            var m = new Machine(
                Clean(host["ProcessorName"]?.GetValue<string>() ?? "unknown"),
                host["PhysicalCoreCount"]?.GetValue<int>() ?? 0,
                host["LogicalCoreCount"]?.GetValue<int>() ?? 0,
                host["OsVersion"]?.GetValue<string>() ?? "unknown");
            if (machine is not null && !machine.SameHardware(m)) throw new InvalidOperationException("Reports in one run come from different machines.");
            machine = m;
            runtime = RuntimeName(host["RuntimeVersion"]?.GetValue<string>() ?? "unknown");

            foreach (JsonNode? b in root["Benchmarks"]?.AsArray() ?? [])
            {
                if (b is null) continue;
                string cls = b["Type"]?.GetValue<string>() ?? "";
                string method = b["Method"]?.GetValue<string>() ?? "";
                string parameters = b["Parameters"]?.GetValue<string>() ?? "";
                string display = b["DisplayInfo"]?.GetValue<string>() ?? "";
                int? length = ParseLength(parameters);
                string key = BenchmarkPair.CaseKey(cls, method, length);
                if (!display.Contains(": " + jobId + "(", StringComparison.Ordinal) && !display.Contains(": " + jobId + " ", StringComparison.Ordinal))
                    throw new InvalidOperationException($"{key} was measured with a job other than {jobId} ({display}); only {jobId} runs are read here.");
                JsonNode? stats = b["Statistics"];
                if (stats is null)
                {
                    skipped.Add(key + ": no statistics (the benchmark failed)");
                    continue;
                }
                double mean = stats["Mean"]!.GetValue<double>();
                double error = stats["ConfidenceInterval"]?["Margin"]?.GetValue<double>() ?? 0;
                if (double.IsNaN(error)) error = 0;
                long allocated = b["Memory"]?["BytesAllocatedPerOperation"]?.GetValue<long>() ?? 0;
                cases[key] = (mean, error, allocated);
            }
        }
        return new MeasuredRun(machine!, runtime, cases, skipped);
    }

    /// <summary>
    /// Replaces the measured cases in <paramref name="file"/>. Refuses a run from different hardware unless
    /// <paramref name="acceptMachine"/>, in which case the file's machine becomes the run's.
    /// </summary>
    public static int Merge(ResultFile file, MeasuredRun run, string commit, bool dirty, DateOnly date, bool acceptMachine)
    {
        if (file.Machine is not null && !file.Machine.SameHardware(run.Machine) && !acceptMachine)
        {
            throw new InvalidOperationException(
                $"This run's machine ({run.Machine}) differs from the one {file.Target}.json records ({file.Machine}). " +
                "Results from different machines can't share a table; pass --accept-machine to replace the recorded machine.");
        }
        file.Machine = run.Machine;
        string day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var (key, (mean, error, allocated)) in run.Cases)
        {
            file.Cases[key] = new CaseResult(Round(mean), Round(error), allocated, run.Runtime, day, commit, dirty);
        }
        return run.Cases.Count;
    }

    private static double Round(double ns) => Math.Round(ns, ns < 100 ? 3 : 1, MidpointRounding.AwayFromZero);

    private static int? ParseLength(string parameters)
    {
        foreach (string p in parameters.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = p.Split('=');
            if (kv.Length == 2 && kv[0] == "Length") return int.Parse(kv[1], CultureInfo.InvariantCulture);
        }
        return null;
    }

    /// <summary>".NET 10.0.1 (10.0.125.57005), X64 RyuJIT x86-64-v3" becomes ".NET 10.0.1".</summary>
    private static string RuntimeName(string version)
    {
        int paren = version.IndexOf(" (", StringComparison.Ordinal);
        string name = paren > 0 ? version[..paren] : version;
        int comma = name.IndexOf(',', StringComparison.Ordinal);
        return (comma > 0 ? name[..comma] : name).Trim();
    }

    private static string Clean(string processor) => string.Join(' ', processor.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
