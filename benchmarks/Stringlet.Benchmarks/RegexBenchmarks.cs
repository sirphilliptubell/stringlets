using System;
using System.Text;
using System.Text.RegularExpressions;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Regex matching and splitting over a ~1,000-char slice (spec: regex-matching): the runtime on <c>ToString()</c>, the
/// runtime's span enumerators (index/length only, <c>ref struct</c>), and the Stringlet members. Each benchmark sums
/// the lengths so every match is used.
/// </summary>
[MemoryDiagnoser]
public class RegexBenchmarks
{
    private static readonly Regex Word = new(@"\w+", RegexOptions.Compiled);
    private static readonly Regex Separator = new(@"\s*,\s*", RegexOptions.Compiled);
    private Stringlet _words;
    private Stringlet _csv;

    [GlobalSetup]
    public void Setup()
    {
        var sb = new StringBuilder("header: ");
        while (sb.Length < 1020) sb.Append("The quick brown fox jumps over the lazy dog. ");
        string text = sb.ToString();
        _words = new Stringlet(text, 8, 1000);
        var csv = new StringBuilder("row: ");
        for (int i = 0; csv.Length < 1020; i++) csv.Append("field").Append(i).Append(i % 3 == 0 ? " , " : ",");
        _csv = new Stringlet(csv.ToString(), 5, 1000);
    }

    [Benchmark(Baseline = true)]
    public int Matches_ToString()
    {
        int n = 0;
        foreach (Match m in Word.Matches(_words.ToString())) n += m.Value.Length;
        return n;
    }

    [Benchmark]
    public int Runtime_EnumerateMatches_Span()
    {
        int n = 0;
        foreach (ValueMatch m in Word.EnumerateMatches(_words.AsSpan())) n += m.Length;
        return n;
    }

    [Benchmark]
    public int Stringlet_EnumerateMatches()
    {
        int n = 0;
        foreach (Stringlet m in _words.EnumerateMatches(Word)) n += m.Length;
        return n;
    }

    [Benchmark]
    public int Split_ToString()
    {
        int n = 0;
        foreach (string piece in Separator.Split(_csv.ToString())) n += piece.Length;
        return n;
    }

    [Benchmark]
    public int Runtime_EnumerateSplits_Span()
    {
        int n = 0;
        foreach (Range r in Separator.EnumerateSplits(_csv.AsSpan())) n += r.GetOffsetAndLength(_csv.Length).Length;
        return n;
    }

    [Benchmark]
    public int Stringlet_EnumerateSplit()
    {
        int n = 0;
        foreach (Stringlet piece in _csv.EnumerateSplit(Separator)) n += piece.Length;
        return n;
    }
}
