using System;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>Single-operation costs: string vs Stringlet vs ReadOnlySpan&lt;char&gt;.</summary>
[MemoryDiagnoser]
public class MicroBenchmarks
{
    // Instance fields, not constants, so the JIT cannot fold the span variants away.
    private string Text = "  The Quick Brown Fox, jumps over the lazy dog; and then some more words follow here.  ";
    private Stringlet _view;
    private string _other = "";

    [GlobalSetup]
    public void Setup()
    {
        _view = Text;
        _other = new string(Text.ToCharArray());
    }

    [Benchmark] public int Substring_string() => Text.Substring(2).Substring(4, 30).Substring(3).Length;
    [Benchmark] public int Substring_Stringlet() => _view.Substring(2).Substring(4, 30).Substring(3).Length;
    [Benchmark] public int Substring_span() => Text.AsSpan(2).Slice(4, 30).Slice(3).Length;

    [Benchmark] public int Split_string() => Text.Split(' ').Length;
    [Benchmark] public int Split_Stringlet() => _view.Split(' ').Length;

    [Benchmark]
    public int EnumerateSplit_Stringlet()
    {
        int n = 0;
        foreach (Stringlet _ in _view.EnumerateSplit(' ')) n++;
        return n;
    }

    [Benchmark] public int Trim_string() => Text.Trim().Length;
    [Benchmark] public int Trim_Stringlet() => _view.Trim().Length;
    [Benchmark] public int Trim_span() => Text.AsSpan().Trim().Length;

    [Benchmark] public int IndexOf_string() => Text.IndexOf("lazy", StringComparison.Ordinal);
    [Benchmark] public int IndexOf_Stringlet() => _view.IndexOf("lazy", StringComparison.Ordinal);
    [Benchmark] public int IndexOf_span() => Text.AsSpan().IndexOf("lazy".AsSpan());

    [Benchmark] public bool Equals_string() => Text.Equals(_other);
    [Benchmark] public bool Equals_Stringlet() => _view.Equals(_other);

    [Benchmark] public int GetHashCode_string() => Text.Substring(10, 40).GetHashCode();
    [Benchmark] public int GetHashCode_Stringlet() => _view.Substring(10, 40).GetHashCode();

    [Benchmark] public int NoOpReplace_string() => Text.Replace("zebra", "horse").Length;
    [Benchmark] public int NoOpReplace_Stringlet() => _view.Replace("zebra", "horse").Length;
}
