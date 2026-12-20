using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Reading every line of a file (spec: line-reading, "Performance"): <c>File.ReadLines</c>, <c>File.ReadAllText</c> +
/// <c>EnumerateLines</c>, and <c>Stringlet.ReadLines</c> at three block sizes, plus the async pair. Each method sums the
/// line lengths so the lines are used. Inputs: moby-dick (~1.2 MB) and the generated 200k-line log (~16 MB), both UTF-8
/// files in the temp directory.
/// </summary>
[MemoryDiagnoser]
public class LineReadingBenchmarks
{
    private string _path = null!;

    [Params("moby-dick", "log")]
    public string Input { get; set; } = "moby-dick";

    [GlobalSetup]
    public void Setup()
    {
        string text = Input == "log" ? Datasets.Log() : Datasets.MobyDick();
        _path = Path.Combine(Path.GetTempPath(), $"stringlet-bench-{Input}.txt");
        File.WriteAllText(_path, text, new UTF8Encoding(false));
    }

    [GlobalCleanup]
    public void Cleanup() => File.Delete(_path);

    private StreamReader Open() =>
        new(new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan), Encoding.UTF8, true);

    [Benchmark(Baseline = true)]
    public long FileReadLines()
    {
        long n = 0;
        foreach (string line in File.ReadLines(_path)) n += line.Length;
        return n;
    }

    [Benchmark]
    public long ReadAllTextEnumerateLines()
    {
        long n = 0;
        foreach (Stringlet line in new Stringlet(File.ReadAllText(_path)).EnumerateLines()) n += line.Length;
        return n;
    }

    [Benchmark]
    public long StringletReadLines()
    {
        long n = 0;
        foreach (Stringlet line in Stringlet.ReadLines(_path)) n += line.Length;
        return n;
    }

    [Benchmark]
    public long StringletReadLines8K() => ReadWithBlockSize(8_192);

    [Benchmark]
    public long StringletReadLines16K() => ReadWithBlockSize(16_384);

    [Benchmark]
    public long StringletReadLines32K() => ReadWithBlockSize(32_768);

    private long ReadWithBlockSize(int blockSize)
    {
        long n = 0;
        using StreamReader reader = Open();
        foreach (Stringlet line in Stringlet.ReadLines(reader, blockSize)) n += line.Length;
        return n;
    }

    [Benchmark]
    public async Task<long> FileReadLinesAsync()
    {
        long n = 0;
        await foreach (string line in File.ReadLinesAsync(_path)) n += line.Length;
        return n;
    }

    [Benchmark]
    public async Task<long> StringletReadLinesAsync()
    {
        long n = 0;
        await foreach (Stringlet line in Stringlet.ReadLinesAsync(_path)) n += line.Length;
        return n;
    }
}
