using System;
using System.Collections.Generic;
using System.Linq;

namespace Stringlets.BenchmarkTools;

/// <summary>One case of a pair on one target: the Stringlet result against its baseline.</summary>
internal sealed record PairCase(BenchmarkPair Pair, string Target, int? Length, CaseResult Baseline, CaseResult Stringlet)
{
    public double Ratio => Baseline.MeanNs <= 0 ? double.NaN : Stringlet.MeanNs / Baseline.MeanNs;
    public long ExtraBytes => Stringlet.AllocatedBytes - Baseline.AllocatedBytes;
    public bool Flagged => FlagRule.IsSlower(Baseline, Stringlet) || ExtraBytes > 0;
    public bool Faster => FlagRule.IsSlower(Stringlet, Baseline);
    public bool MuchFaster => Faster && FlagRule.IsMuchFaster(Baseline, Stringlet);
}

/// <summary>ADR 0002's bar as a rule (design D9, spec: "Slower results need an explanation").</summary>
internal static class FlagRule
{
    public const double RelativeMargin = 1.10;
    public const double AbsoluteMarginNs = 2.0;

    /// <summary>
    /// Slower beyond both errors by more than 10%, and by more than 2 ns in the means; the 2 ns floor is the fixed
    /// delegation overhead ADR 0002 allows. With the arguments swapped it says the Stringlet side is clearly faster.
    /// </summary>
    public static bool IsSlower(CaseResult baseline, CaseResult stringlet) =>
        stringlet.MeanNs - stringlet.ErrorNs > RelativeMargin * (baseline.MeanNs + baseline.ErrorNs)
        && stringlet.MeanNs - baseline.MeanNs > AbsoluteMarginNs;

    /// <summary>At most this share of the counterpart's time, beyond both errors, marks a member as much faster (twice as fast).</summary>
    public const double MuchFasterShare = 0.5;

    public static bool IsMuchFaster(CaseResult baseline, CaseResult stringlet) =>
        stringlet.MeanNs + stringlet.ErrorNs <= MuchFasterShare * (baseline.MeanNs - baseline.ErrorNs);

    /// <summary>Every case with both sides stored, per target, in catalog order.</summary>
    public static IEnumerable<PairCase> Cases(BenchmarkCatalog catalog, IReadOnlyDictionary<string, ResultFile> results)
    {
        foreach (BenchmarkPair pair in catalog.Pairs)
        {
            foreach (string target in Targets.All)
            {
                if (!results.TryGetValue(target, out ResultFile? file)) continue;
                IEnumerable<int?> lengths = pair.Lengths.Count == 0 ? [null] : pair.Lengths.Select(l => (int?)l);
                foreach (int? length in lengths)
                {
                    if (file.Cases.TryGetValue(BenchmarkPair.CaseKey(pair.Class, pair.BaselineMethod, length), out CaseResult? b)
                        && file.Cases.TryGetValue(BenchmarkPair.CaseKey(pair.Class, pair.StringletMethod, length), out CaseResult? s))
                    {
                        yield return new PairCase(pair, target, length, b, s);
                    }
                }
            }
        }
    }

    public static string MemberKey(BenchmarkPair pair) => pair.Type + "." + pair.Member;
}

/// <summary>What <c>check</c> found: failures break the build; warnings (stale results) only inform.</summary>
internal sealed record CheckReport(IReadOnlyList<string> Failures, IReadOnlyList<string> Warnings);

internal static class Checker
{
    /// <summary>
    /// Flagged members need an explanation and explanations need a flagged member; stale results, given as the
    /// <paramref name="staleMembers"/> the call graph found, are warnings.
    /// </summary>
    public static CheckReport Check(BenchmarkCatalog catalog, CoverageList coverage, IReadOnlyDictionary<string, ResultFile> results, IReadOnlyCollection<string>? staleMembers = null)
    {
        var failures = new List<string>();
        var warnings = new List<string>();
        failures.AddRange(catalog.Problems.Select(p => "Naming: " + p));

        var flagged = FlagRule.Cases(catalog, results).Where(c => c.Flagged).GroupBy(c => FlagRule.MemberKey(c.Pair)).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        foreach (var (member, cases) in flagged.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (coverage.Explanations.ContainsKey(member)) continue;
            string worst = string.Join("; ", cases.Take(4).Select(Describe));
            failures.Add($"{member} is slower than its counterpart or allocates more, with no explanation in coverage.json: {worst}{(cases.Count > 4 ? $"; and {cases.Count - 4} more" : "")}");
        }
        foreach (string member in coverage.Explanations.Keys.Where(k => !flagged.ContainsKey(k)))
        {
            failures.Add($"{member} has an explanation in coverage.json but no flagged result; remove it.");
        }
        if (staleMembers is not null)
        {
            warnings.AddRange(staleMembers.Order(StringComparer.Ordinal).Select(m => $"{m}: stored results predate a change to code it reaches; re-run its benchmarks."));
        }
        return new CheckReport(failures, warnings);
    }

    public static string Describe(PairCase c) =>
        $"{c.Pair.Title} on {c.Target}{(c.Length is null ? "" : $" at {c.Length}")}: {c.Stringlet.MeanNs:0.###} ns vs {c.Baseline.MeanNs:0.###} ns" +
        (c.ExtraBytes > 0 ? $", +{c.ExtraBytes} B" : "");
}
