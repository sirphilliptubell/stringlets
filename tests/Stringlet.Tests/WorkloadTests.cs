#if NET10_0_OR_GREATER && !STRINGLET_NETSTANDARD
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Stringlets.Benchmarks;

namespace Stringlets.Tests;

/// <summary>Keeps the README benchmarks honest (spec: stringlet-benchmarks).</summary>
public class WorkloadTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string BenchmarkDir = Path.Combine(RepoRoot, "benchmarks", "Stringlet.Benchmarks");

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Stringlet.slnx"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("repo root not found");
    }

    private static SortedDictionary<string, T> Normalize<T>(IEnumerable<KeyValuePair<string, T>> map) => new(map.ToDictionary(p => p.Key, p => p.Value), StringComparer.Ordinal);

    private static SortedDictionary<string, T> Normalize<T>(IEnumerable<KeyValuePair<Stringlet, T>> map) => Normalize(map.Select(p => KeyValuePair.Create(p.Key.ToString(), p.Value)));

    [Test]
    public async Task WordFrequencyVariantsAgree()
    {
        string text = Datasets.MobyDick(BenchmarkDir);
        var expected = Normalize(Workloads_string.WordFrequency(text));
        await Assert.That(expected.Count).IsGreaterThan(15_000);
        await Assert.That(Normalize(Workloads_Stringlet.WordFrequency(text))).IsEquivalentTo(expected);
        await Assert.That(Normalize(Workloads_Enumerator.WordFrequency(text))).IsEquivalentTo(expected);
    }

    [Test]
    public async Task CsvVariantsAgree()
    {
        string csv = Datasets.Csv(5_000);
        var expected = Normalize(Workloads_string.CsvTotalsByCity(csv));
        await Assert.That(expected.Count).IsEqualTo(8);
        await Assert.That(Normalize(Workloads_Stringlet.CsvTotalsByCity(csv))).IsEquivalentTo(expected);
        await Assert.That(Normalize(Workloads_Enumerator.CsvTotalsByCity(csv))).IsEquivalentTo(expected);
    }

    [Test]
    public async Task LogVariantsAgree()
    {
        string log = Datasets.Log(10_000);
        var expected = Normalize(Workloads_string.ErrorsByComponent(log));
        await Assert.That(expected.Count).IsEqualTo(7);
        await Assert.That(Normalize(Workloads_Stringlet.ErrorsByComponent(log))).IsEquivalentTo(expected);
        await Assert.That(Normalize(Workloads_Enumerator.ErrorsByComponent(log))).IsEquivalentTo(expected);
    }

    [Test]
    public async Task GeneratedDataIsDeterministic()
    {
        static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
        string csv = Datasets.Csv(), log = Datasets.Log();
        await Assert.That(Hash(Datasets.Csv())).IsEqualTo(Hash(csv));
        await Assert.That(Hash(Datasets.Log())).IsEqualTo(Hash(log));
        await Assert.That(csv.Count(c => c == '\n')).IsEqualTo(100_001);
        await Assert.That(log.Count(c => c == '\n')).IsEqualTo(200_000);
        // Pinned so a change to the generators (or a runtime-dependent formatting difference) is noticed.
        await Assert.That(Hash(csv)).IsEqualTo(ExpectedCsvHash);
        await Assert.That(Hash(log)).IsEqualTo(ExpectedLogHash);
    }

    private const string ExpectedCsvHash = "2E717B0A310B8E2451D19548ADDB1C84C0F2DDF240CC126E30D7671B86874D8B";
    private const string ExpectedLogHash = "A84C187C57F907773FCB35CE9C55094944AF206C34AA38960A24EA69980CD682";

    [Test]
    public async Task StringAndStringletWorkloadsDifferOnlyInTypeNames()
    {
        string stringSource = File.ReadAllText(Path.Combine(BenchmarkDir, "Workloads", "Workloads.string.cs"));
        string stringletSource = File.ReadAllText(Path.Combine(BenchmarkDir, "Workloads", "Workloads.Stringlet.cs"));
        string renamed = Regex.Replace(
            stringSource.Replace("StringComparer", "StringletComparer").Replace("Workloads_string", "Workloads_Stringlet"),
            @"\bstring\b",
            "Stringlet");
        await Assert.That(renamed).IsEqualTo(stringletSource);
    }

    [Test]
    public async Task MobyDickHasNoGutenbergBoilerplate()
    {
        string text = Datasets.MobyDick(BenchmarkDir);
        await Assert.That(text.Contains("Gutenberg", StringComparison.OrdinalIgnoreCase)).IsFalse();
        await Assert.That(text.StartsWith("MOBY-DICK;", StringComparison.Ordinal)).IsTrue();
    }
}
#endif
