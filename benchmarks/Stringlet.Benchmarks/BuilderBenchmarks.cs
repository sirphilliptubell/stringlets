using System;
using System.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Stringlets.Benchmarks;

/// <summary>
/// StringBuilder vs StringletBuilder vs ValueStringletBuilder on the content shapes of the spec (stringlet-builder,
/// "Builder benchmarks and documentation"): append every piece then ToString, and ToString alone on a filled builder.
/// "Reused" clears and refills one builder, which is how the pooled builder is meant to be used.
/// </summary>
[MemoryDiagnoser]
public class BuilderBenchmarks
{
    private Stringlet[] _pieces = Array.Empty<Stringlet>();
    private readonly StringBuilder _reusedSb = new();
    private readonly StringletBuilder _reused = new();
    private readonly StringBuilder _filledSb = new();
    private readonly StringletBuilder _filled = new();

    /// <summary>Short: 10,000 words (2–9 chars). Medium: 1,000 × 40-char slices. Large: 100 × 1,000-char slices.</summary>
    [Params("Short", "Medium", "Large")]
    public string Shape { get; set; } = "Short";

    [GlobalSetup]
    public void Setup()
    {
        var sb = new StringBuilder();
        for (int i = 0; sb.Length < 200_000; i++) sb.Append("The quick brown fox jumps over the lazy dog, line ").Append(i).Append(".\n");
        string text = sb.ToString();
        (int count, int length) = Shape switch { "Short" => (10_000, 0), "Medium" => (1_000, 40), _ => (100, 1_000) };
        _pieces = new Stringlet[count];
        if (length == 0)
        {
            Stringlet[] words = new Stringlet(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < count; i++) _pieces[i] = words[i];
        }
        else
        {
            for (int i = 0; i < count; i++) _pieces[i] = new Stringlet(text, i * 97 % (text.Length - length), length);
        }
        foreach (Stringlet p in _pieces) _filledSb.Append(p.AsSpan());
        foreach (Stringlet p in _pieces) _filled.Append(p);
    }

    [Benchmark(Baseline = true)]
    public string Append_StringBuilder()
    {
        var b = new StringBuilder();
        foreach (Stringlet p in _pieces) b.Append(p.AsSpan());
        return b.ToString();
    }

    [Benchmark]
    public string Append_StringBuilder_Reused()
    {
        _reusedSb.Clear();
        foreach (Stringlet p in _pieces) _reusedSb.Append(p.AsSpan());
        return _reusedSb.ToString();
    }

    [Benchmark]
    public string Append_StringletBuilder()
    {
        var b = new StringletBuilder();
        foreach (Stringlet p in _pieces) b.Append(p);
        string result = b.ToString();
        b.Dispose();
        return result;
    }

    [Benchmark]
    public string Append_StringletBuilder_Reused()
    {
        _reused.Clear();
        foreach (Stringlet p in _pieces) _reused.Append(p);
        return _reused.ToString();
    }

    [Benchmark]
    public string Append_ValueStringletBuilder()
    {
        var b = new ValueStringletBuilder(stackalloc char[512]);
        foreach (Stringlet p in _pieces) b.Append(p);
        string result = b.ToString();
        b.Dispose();
        return result;
    }

    [Benchmark]
    public string ToString_StringBuilder() => _filledSb.ToString();

    [Benchmark]
    public string ToString_StringletBuilder() => _filled.ToString();
}

/// <summary>Mixed text and numbers, and interpolation: 1,000 lines each.</summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class BuilderFormattingBenchmarks
{
    private Stringlet[] _words = Array.Empty<Stringlet>();

    [GlobalSetup]
    public void Setup()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 300; i++) sb.Append("The quick brown fox jumps over the lazy dog ");
        _words = new Stringlet(sb.ToString()).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Mixed")]
    public string Mixed_StringBuilder()
    {
        var b = new StringBuilder();
        for (int i = 0; i < 1000; i++) b.Append(_words[i].AsSpan()).Append('=').Append(i * 37).Append("; ").Append(i / 7.0).Append('\n');
        return b.ToString();
    }

    [Benchmark, BenchmarkCategory("Mixed")]
    public string Mixed_StringletBuilder()
    {
        var b = new StringletBuilder();
        for (int i = 0; i < 1000; i++) b.Append(_words[i]).Append('=').Append(i * 37).Append("; ").Append(i / 7.0).Append('\n');
        string result = b.ToString();
        b.Dispose();
        return result;
    }

    [Benchmark, BenchmarkCategory("Mixed")]
    public string Mixed_ValueStringletBuilder()
    {
        var b = new ValueStringletBuilder(stackalloc char[512]);
        for (int i = 0; i < 1000; i++)
        {
            b.Append(_words[i]);
            b.Append('=');
            b.Append(i * 37);
            b.Append("; ");
            b.Append(i / 7.0);
            b.Append('\n');
        }
        string result = b.ToString();
        b.Dispose();
        return result;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Interpolation")]
    public string Interpolation_StringBuilder()
    {
        var b = new StringBuilder();
        for (int i = 0; i < 1000; i++) b.Append($"{_words[i].AsSpan()}={i * 37,6}; {i / 7.0:F2}\n");
        return b.ToString();
    }

    [Benchmark, BenchmarkCategory("Interpolation")]
    public string Interpolation_StringletBuilder()
    {
        var b = new StringletBuilder();
        for (int i = 0; i < 1000; i++) b.Append($"{_words[i]}={i * 37,6}; {i / 7.0:F2}\n");
        string result = b.ToString();
        b.Dispose();
        return result;
    }

    [Benchmark, BenchmarkCategory("Interpolation")]
    public string Interpolation_ValueStringletBuilder()
    {
        var b = new ValueStringletBuilder(stackalloc char[512]);
        for (int i = 0; i < 1000; i++) b.Append($"{_words[i]}={i * 37,6}; {i / 7.0:F2}\n");
        string result = b.ToString();
        b.Dispose();
        return result;
    }
}

/// <summary>Where referencing a slice starts to beat copying it (tunes StringletBuilder.CopyThreshold).</summary>
[MemoryDiagnoser]
public class BuilderThresholdBenchmarks
{
    private Stringlet[] _pieces = Array.Empty<Stringlet>();
    private readonly StringletBuilder _builder = new();

    [Params(32, 48, 64, 128)]
    public int Length { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        string text = new string('a', 100_000);
        _pieces = new Stringlet[100];
        for (int i = 0; i < _pieces.Length; i++) _pieces[i] = new Stringlet(text, i * 7, Length);
    }

    /// <summary>Append(ReadOnlySpan) always copies.</summary>
    [Benchmark(Baseline = true)]
    public string Copy()
    {
        _builder.Clear();
        foreach (Stringlet p in _pieces) _builder.Append(p.AsSpan());
        return _builder.ToString();
    }

    /// <summary>Append(Stringlet) references pieces at or above the threshold.</summary>
    [Benchmark]
    public string Reference()
    {
        _builder.Clear();
        foreach (Stringlet p in _pieces) _builder.Append(p);
        return _builder.ToString();
    }
}
