using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Turning repeated token slices into strings (spec: string-pooling): <c>ToString()</c> each time, against
/// <see cref="StringletPool.GetOrAdd(Stringlet)"/> and a <c>HashSet&lt;string&gt;</c> span alternate lookup used as a
/// pool. 10,000 slices of 6-24 characters from one string; the pools are warm, so every call is a hit.
/// </summary>
[MemoryDiagnoser]
public class StringletPoolBenchmarks
{
    private const int Tokens = 10_000;

    private Stringlet[] _tokens = null!;
    private StringletPool _pool = null!;
    private HashSet<string> _set = null!;

    [Params(50, 5000)]
    public int Distinct { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(1);
        string[] words = Enumerable.Range(0, Distinct).Select(i => "token_" + i.ToString("x") + new string('z', random.Next(0, 12))).ToArray();
        var text = new StringBuilder();
        var ranges = new (int Start, int Length)[Tokens];
        for (int i = 0; i < Tokens; i++)
        {
            string w = words[random.Next(words.Length)];
            ranges[i] = (text.Length, w.Length);
            text.Append(w).Append(',');
        }

        string source = text.ToString();
        _tokens = ranges.Select(r => new Stringlet(source, r.Start, r.Length)).ToArray();
        _pool = new StringletPool();
        _set = new HashSet<string>();
        StringletPool();
        HashSetAlternateLookup();
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = Tokens)]
    public int ToStringEach()
    {
        int n = 0;
        foreach (Stringlet t in _tokens) n += t.ToString().Length;
        return n;
    }

    [Benchmark(OperationsPerInvoke = Tokens)]
    public int StringletPool()
    {
        int n = 0;
        foreach (Stringlet t in _tokens) n += _pool.GetOrAdd(t).Length;
        return n;
    }

    [Benchmark(OperationsPerInvoke = Tokens)]
    public int HashSetAlternateLookup()
    {
        HashSet<string>.AlternateLookup<ReadOnlySpan<char>> lookup = _set.GetAlternateLookup<ReadOnlySpan<char>>();
        int n = 0;
        foreach (Stringlet t in _tokens)
        {
            if (!lookup.TryGetValue(t.AsSpan(), out string? s))
            {
                s = t.ToString();
                _set.Add(s);
            }
            n += s.Length;
        }
        return n;
    }
}
