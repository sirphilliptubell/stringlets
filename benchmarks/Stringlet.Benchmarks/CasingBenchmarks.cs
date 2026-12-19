using System;
using System.Text;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// <see cref="Stringlet.ToString(Casing)"/> against the two-step <c>ToUpperInvariant().ToString()</c> and against
/// <see cref="string.ToUpperInvariant"/> on an already-materialized string (spec: casing-conversion).
/// "Slice" converts part of a longer string; "Whole" converts a view of a whole string.
/// </summary>
[MemoryDiagnoser]
public class CasingBenchmarks
{
    private string _source = "";
    private string _sliceString = "";
    private Stringlet _view;

    [Params(16, 256, 4096)]
    public int Length { get; set; }

    [Params("Slice", "Whole")]
    public string View { get; set; } = "Slice";

    /// <summary>Ascii: English text. Mixed: one accented letter in eight.</summary>
    [Params("Ascii", "Mixed")]
    public string Text { get; set; } = "Ascii";

    [GlobalSetup]
    public void Setup()
    {
        var sb = new StringBuilder();
        string sentence = Text == "Ascii" ? "The quick brown fox jumps over the lazy dog. " : "Thé quick brówn fox jümps över thé lazy dög. ";
        while (sb.Length < Length + 20) sb.Append(sentence);
        string text = sb.ToString(0, Length + 20);
        _source = View == "Slice" ? text : text.Substring(10, Length);
        _view = View == "Slice" ? new Stringlet(text, 10, Length) : new Stringlet(_source);
        _sliceString = _view.ToString();
    }

    [Benchmark(Baseline = true)]
    public string String_ToUpperInvariant() => _sliceString.ToUpperInvariant();

    [Benchmark]
    public string Stringlet_ToUpperInvariant_ToString() => _view.ToUpperInvariant().ToString();

    [Benchmark]
    public string Stringlet_ToString_UpperInvariant() => _view.ToString(Casing.UpperInvariant);

    [Benchmark]
    public string Stringlet_ToString_UpperAscii() => _view.ToString(Casing.UpperAscii);
}

/// <summary>
/// Builder casing appends against appending a pre-converted string: 1,000 × 40-char slices, uppercased invariantly.
/// </summary>
[MemoryDiagnoser]
public class BuilderCasingBenchmarks
{
    private Stringlet[] _pieces = Array.Empty<Stringlet>();
    private readonly StringBuilder _reusedSb = new();
    private readonly StringletBuilder _reused = new();

    [GlobalSetup]
    public void Setup()
    {
        var sb = new StringBuilder();
        for (int i = 0; sb.Length < 100_000; i++) sb.Append("The quick brown fox jumps over the lazy dog, line ").Append(i).Append(".\n");
        string text = sb.ToString();
        _pieces = new Stringlet[1_000];
        for (int i = 0; i < _pieces.Length; i++) _pieces[i] = new Stringlet(text, i * 97 % (text.Length - 40), 40);
    }

    [Benchmark(Baseline = true)]
    public string StringBuilder_AppendConverted()
    {
        _reusedSb.Clear();
        foreach (Stringlet p in _pieces) _reusedSb.Append(p.ToString().ToUpperInvariant());
        return _reusedSb.ToString();
    }

    [Benchmark]
    public string StringBuilder_ThenConvert()
    {
        _reusedSb.Clear();
        foreach (Stringlet p in _pieces) _reusedSb.Append(p.AsSpan());
        return _reusedSb.ToString().ToUpperInvariant();
    }

    [Benchmark]
    public string StringletBuilder_AppendCasing()
    {
        _reused.Clear();
        foreach (Stringlet p in _pieces) _reused.Append(p, Casing.UpperInvariant);
        return _reused.ToString();
    }

    [Benchmark]
    public string ValueStringletBuilder_AppendCasing()
    {
        var v = new ValueStringletBuilder(stackalloc char[512]);
        foreach (Stringlet p in _pieces) v.Append(p, Casing.UpperInvariant);
        string result = v.ToString();
        v.Dispose();
        return result;
    }
}
