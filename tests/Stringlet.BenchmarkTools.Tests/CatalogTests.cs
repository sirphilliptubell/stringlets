using System.Linq;
using System.Threading.Tasks;
using Stringlets.Benchmarks.Reference;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>Benchmark names, pairing and per-target discovery (design D1), and the shared inputs (design D2).</summary>
public class CatalogTests
{
    [Test]
    [Arguments("IndexOf_string", "IndexOf", "", "Baseline")]
    [Arguments("IndexOf_Stringlet", "IndexOf", "", "Stringlet")]
    [Arguments("IndexOf_IgnoreCase_Stringlet", "IndexOf", "IgnoreCase", "Stringlet")]
    [Arguments("Equals_IgnoreCase_NonAscii_string", "Equals", "IgnoreCase_NonAscii", "Baseline")]
    public async Task ParsesConventionalNames(string method, string member, string variant, string side)
    {
        await Assert.That(BenchmarkName.TryParse(method, out BenchmarkName name)).IsTrue();
        await Assert.That(name).IsEqualTo(new BenchmarkName(member, variant, System.Enum.Parse<Side>(side)));
        await Assert.That(name.MethodName).IsEqualTo(method);
    }

    [Test]
    [Arguments("IndexOf")]
    [Arguments("IndexOf_String")]
    [Arguments("indexOf_string")]
    [Arguments("IndexOf__string")]
    [Arguments("_Stringlet")]
    public async Task RejectsOtherNames(string method)
    {
        await Assert.That(BenchmarkName.TryParse(method, out _)).IsFalse();
    }

    private const string Fixture = """
        using BenchmarkDotNet.Attributes;
        [BenchmarkCategory("Reference", "Stringlet")]
        public class SearchReference
        {
            [Params(8, 32)] public int Length { get; set; }
            [Benchmark] public int IndexOf_string() => 0;
            [Benchmark] public int IndexOf_Stringlet() => 0;
        #if NET
            [Benchmark] public int EnumerateRunes_string() => 0;
            [Benchmark] public int EnumerateRunes_Stringlet() => 0;
        #endif
            [Benchmark] public int Trim_string() => 0;
            [Benchmark] public int Lonely_Stringlet() => 0;
            [Benchmark] public int BadName() => 0;
            public int Helper_string() => 0;
        }
        [BenchmarkCategory("Workload")]
        public class OtherBenchmarks { [Benchmark] public int X_string() => 0; [Benchmark] public int X_Stringlet() => 0; }
        """;

    [Test]
    public async Task PairsMethodsAndRecordsTargetsAndLengths()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.FromSources([("Fixture.cs", Fixture)]);
        await Assert.That(catalog.Pairs.Select(p => p.Member).ToArray()).IsEquivalentTo(new[] { "EnumerateRunes", "IndexOf" });
        BenchmarkPair indexOf = catalog.Pairs.Single(p => p.Member == "IndexOf");
        await Assert.That(indexOf.Lengths).IsEquivalentTo(new[] { 8, 32 });
        await Assert.That(indexOf.Targets.ToArray()).IsEquivalentTo(new[] { "net10.0", "net48", "net8.0" });
        await Assert.That(catalog.Pairs.Single(p => p.Member == "EnumerateRunes").Targets.ToArray()).IsEquivalentTo(new[] { "net10.0", "net8.0" });
        await Assert.That(indexOf.CaseKeys(Side.Stringlet).ToArray()).IsEquivalentTo(new[] { "SearchReference.IndexOf_Stringlet|Length=8", "SearchReference.IndexOf_Stringlet|Length=32" });
    }

    [Test]
    public async Task ReportsUnpairedAndMisnamedMethods()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.FromSources([("Fixture.cs", Fixture)]);
        await Assert.That(catalog.Problems.Count).IsEqualTo(3);
        await Assert.That(catalog.Problems.Any(p => p.Contains("Trim_string", System.StringComparison.Ordinal))).IsTrue();
        await Assert.That(catalog.Problems.Any(p => p.Contains("Lonely_Stringlet", System.StringComparison.Ordinal))).IsTrue();
        await Assert.That(catalog.Problems.Any(p => p.Contains("BadName", System.StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task InputsAreDeterministicAndViewsAreOffset()
    {
        foreach (int length in new[] { 8, 32, 256 })
        {
            string words = ReferenceInput.Words(length);
            await Assert.That(words).IsEqualTo(ReferenceInput.Words(length));
            await Assert.That(words.Length).IsEqualTo(length);
            await Assert.That(words[0] != ' ' && words[^1] != ' ').IsTrue();
            Stringlet view = ReferenceInput.View(words);
            await Assert.That(view.Start).IsGreaterThan(0);
            await Assert.That(view.ToString()).IsEqualTo(words);
            await Assert.That(ReferenceEquals(ReferenceInput.Copy(words), words)).IsFalse();
        }
        await Assert.That(ReferenceInput.Words(256).Count(c => c == ' ')).IsGreaterThan(256 / 10);
    }
}
