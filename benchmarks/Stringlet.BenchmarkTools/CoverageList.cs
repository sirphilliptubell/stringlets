using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stringlets.BenchmarkTools;

/// <summary>
/// <c>benchmarks/coverage.json</c>: only the exceptions to "every public member has a benchmark pair" (design D9).
/// Keys are <c>Type.Member</c>, such as <c>Stringlet.Start</c>.
/// </summary>
internal sealed class CoverageList
{
    /// <summary>Members deliberately not benchmarked, with the reason the page shows.</summary>
    [JsonPropertyName("notBenchmarked")]
    public SortedDictionary<string, string> NotBenchmarked { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Public types the reference does not cover yet.</summary>
    [JsonPropertyName("notYetMeasured")]
    public List<string> NotYetMeasured { get; set; } = [];

    /// <summary>Why a flagged member is slower than, or allocates more than, its counterpart (ADR 0002).</summary>
    [JsonPropertyName("explanations")]
    public SortedDictionary<string, string> Explanations { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static CoverageList Load(RepoPaths paths) => Parse(File.ReadAllText(paths.CoverageFile));

    public static CoverageList Parse(string json)
    {
        CoverageList list = JsonSerializer.Deserialize<CoverageList>(json, Options) ?? new CoverageList();
        list.NotBenchmarked = new SortedDictionary<string, string>(list.NotBenchmarked, StringComparer.Ordinal);
        list.Explanations = new SortedDictionary<string, string>(list.Explanations, StringComparer.Ordinal);
        return list;
    }

    public void Save(RepoPaths paths) => File.WriteAllText(paths.CoverageFile, JsonSerializer.Serialize(this, Options).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
}
