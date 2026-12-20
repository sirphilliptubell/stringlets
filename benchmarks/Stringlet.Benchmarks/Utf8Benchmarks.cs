using System;
using System.Text;
using System.Text.Unicode;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// UTF-8 output of a slice (spec: utf8-output): the new members against <c>Encoding.UTF8</c> on <c>ToString()</c> and on
/// <c>AsSpan()</c>, and <c>Utf8.TryWrite</c> with a Stringlet hole (which uses <see cref="IUtf8SpanFormattable"/>).
/// </summary>
[MemoryDiagnoser]
public class Utf8Benchmarks
{
    private Stringlet _view;
    private readonly byte[] _buffer = new byte[1024];

    [Params(8, 64)]
    public int Length { get; set; }

    /// <summary>Ascii: English text. Mixed: one accented letter in eight.</summary>
    [Params("Ascii", "Mixed")]
    public string Text { get; set; } = "Ascii";

    [GlobalSetup]
    public void Setup()
    {
        var sb = new StringBuilder();
        string sentence = Text == "Ascii" ? "The quick brown fox jumps over the lazy dog. " : "Thé quick brówn fox jümps över thé lazy dög. ";
        while (sb.Length < Length + 20) sb.Append(sentence);
        _view = new Stringlet(sb.ToString(), 10, Length);
    }

    [Benchmark(Baseline = true)]
    public byte[] Encoding_GetBytes_ToString() => Encoding.UTF8.GetBytes(_view.ToString());

    [Benchmark]
    public byte[] Stringlet_ToUtf8Bytes() => _view.ToUtf8Bytes();

    [Benchmark]
    public int Encoding_GetBytes_AsSpan() => Encoding.UTF8.GetBytes(_view.AsSpan(), _buffer);

    [Benchmark]
    public int Stringlet_TryEncodeToUtf8() => _view.TryEncodeToUtf8(_buffer, out int n) ? n : -1;

    [Benchmark]
    public int Utf8_TryWrite_ToString() => Utf8.TryWrite(_buffer, $"[{_view.ToString()}]", out int n) ? n : -1;

    [Benchmark]
    public int Utf8_TryWrite_Stringlet() => Utf8.TryWrite(_buffer, $"[{_view}]", out int n) ? n : -1;
}

/// <summary>A <see cref="StringletBuilder"/> of 100 × 40-char slices (referenced pieces) encoded to UTF-8.</summary>
[MemoryDiagnoser]
public class BuilderUtf8Benchmarks
{
    private StringletBuilder _builder = new();
    private string _text = "";
    private readonly byte[] _buffer = new byte[16384];

    [GlobalSetup]
    public void Setup()
    {
        string text = string.Concat(System.Linq.Enumerable.Repeat("Thé quick brówn fox jümps över thé lazy dög. ", 100));
        for (int i = 0; i < 100; i++) _builder.Append(new Stringlet(text, i * 41, 40));
        _text = _builder.ToString();
    }

    [GlobalCleanup]
    public void Cleanup() => _builder.Dispose();

    [Benchmark(Baseline = true)]
    public byte[] Encoding_GetBytes_ToString() => Encoding.UTF8.GetBytes(_builder.ToString());

    [Benchmark]
    public byte[] Builder_ToUtf8Bytes() => _builder.ToUtf8Bytes();

    [Benchmark]
    public int Builder_TryEncodeToUtf8() => _builder.TryEncodeToUtf8(_buffer, out int n) ? n : -1;

    [Benchmark]
    public int Builder_GetUtf8ByteCount() => _builder.GetUtf8ByteCount();

    [Benchmark]
    public int String_GetByteCount() => Encoding.UTF8.GetByteCount(_text);

    [Benchmark]
    public int String_GetBytes_Buffer() => Encoding.UTF8.GetBytes(_text, _buffer);
}
