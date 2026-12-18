using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>README showcase: identical code with string vs Stringlet, plus Stringlet's enumerator style.</summary>
[MemoryDiagnoser]
public class WordFrequencyBenchmarks
{
    private string _text = "";

    [GlobalSetup]
    public void Setup() => _text = Datasets.MobyDick();

    [Benchmark(Baseline = true, Description = "string")]
    public Dictionary<string, int> String() => Workloads_string.WordFrequency(_text);

    [Benchmark(Description = "Stringlet")]
    public Dictionary<Stringlet, int> Stringlet() => Workloads_Stringlet.WordFrequency(_text);

    [Benchmark(Description = "Stringlet (enumerators)")]
    public Dictionary<Stringlet, int> Enumerator() => Workloads_Enumerator.WordFrequency(_text);
}

[MemoryDiagnoser]
public class CsvBenchmarks
{
    private string _csv = "";

    [GlobalSetup]
    public void Setup() => _csv = Datasets.Csv();

    [Benchmark(Baseline = true, Description = "string")]
    public Dictionary<string, decimal> String() => Workloads_string.CsvTotalsByCity(_csv);

    [Benchmark(Description = "Stringlet")]
    public Dictionary<Stringlet, decimal> Stringlet() => Workloads_Stringlet.CsvTotalsByCity(_csv);

    [Benchmark(Description = "Stringlet (enumerators)")]
    public Dictionary<Stringlet, decimal> Enumerator() => Workloads_Enumerator.CsvTotalsByCity(_csv);
}

[MemoryDiagnoser]
public class LogBenchmarks
{
    private string _log = "";

    [GlobalSetup]
    public void Setup() => _log = Datasets.Log();

    [Benchmark(Baseline = true, Description = "string")]
    public Dictionary<string, int> String() => Workloads_string.ErrorsByComponent(_log);

    [Benchmark(Description = "Stringlet")]
    public Dictionary<Stringlet, int> Stringlet() => Workloads_Stringlet.ErrorsByComponent(_log);

    [Benchmark(Description = "Stringlet (enumerators)")]
    public Dictionary<Stringlet, int> Enumerator() => Workloads_Enumerator.ErrorsByComponent(_log);
}
