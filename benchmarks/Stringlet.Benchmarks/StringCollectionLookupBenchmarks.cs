using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Looking up a <c>Dictionary&lt;string, int&gt;</c> by Stringlet slices (spec: string-collection-lookups): the extension
/// method against <c>dict[slice.ToString()]</c>, a held <c>AlternateLookup&lt;ReadOnlySpan&lt;char&gt;&gt;</c> (the
/// per-call overhead a cached lookup type would save), a <c>Dictionary&lt;Stringlet, int&gt;</c>, a
/// <c>StringletDictionary&lt;int&gt;</c> (spec: stringlet-dictionary), and the extension
/// through <c>IReadOnlyDictionary</c>. Every probe is a slice of one long string and half of them are keys.
/// </summary>
[MemoryDiagnoser]
public class StringCollectionLookupBenchmarks
{
    private const int Probes = 64;

    private Dictionary<string, int> _dict = null!;
    private IReadOnlyDictionary<string, int> _asInterface = null!;
    private Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> _held;
    private Dictionary<Stringlet, int> _stringletKeyed = null!;
    private StringletDictionary<int> _stringletDictionary = null!;
    private Stringlet[] _probes = null!;

    [Params(8, 32)]
    public int KeyLength { get; set; }

    [Params("Ordinal", "OrdinalIgnoreCase")]
    public string Comparer { get; set; } = "Ordinal";

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        string Word() => new string(Enumerable.Range(0, KeyLength).Select(_ => (char)('a' + random.Next(26))).ToArray());

        string[] keys = Enumerable.Range(0, 100).Select(_ => Word()).Distinct().ToArray();
        StringComparer comparer = Comparer == "Ordinal" ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        _dict = keys.Select((k, i) => (k, i)).ToDictionary(p => p.k, p => p.i, comparer);
        _asInterface = _dict;
        _held = _dict.GetAlternateLookup<ReadOnlySpan<char>>();
        _stringletKeyed = new Dictionary<Stringlet, int>(Comparer == "Ordinal" ? StringletComparer.Ordinal : StringletComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, int> pair in _dict) _stringletKeyed[pair.Key] = pair.Value;
        _stringletDictionary = new StringletDictionary<int>(Comparer == "Ordinal" ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, int> pair in _dict) _stringletDictionary[pair.Key] = pair.Value;

        // One long text; each probe is a slice of it, alternating between a key and a random word.
        string[] words = Enumerable.Range(0, Probes).Select(i => i % 2 == 0 ? keys[random.Next(keys.Length)] : Word()).ToArray();
        string text = string.Join(" ", words);
        _probes = new Stringlet[Probes];
        int start = 0;
        for (int i = 0; i < Probes; i++)
        {
            _probes[i] = new Stringlet(text, start, words[i].Length);
            start += words[i].Length + 1;
        }
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = Probes)]
    public int ToStringLookup()
    {
        int sum = 0;
        foreach (Stringlet p in _probes)
        {
            if (_dict.TryGetValue(p.ToString(), out int v)) sum += v;
        }

        return sum;
    }

    [Benchmark(OperationsPerInvoke = Probes)]
    public int Extension()
    {
        int sum = 0;
        foreach (Stringlet p in _probes)
        {
            if (_dict.TryGetValue(p, out int v)) sum += v;
        }

        return sum;
    }

    [Benchmark(OperationsPerInvoke = Probes)]
    public int HeldAlternateLookup()
    {
        int sum = 0;
        foreach (Stringlet p in _probes)
        {
            if (_held.TryGetValue(p.AsSpan(), out int v)) sum += v;
        }

        return sum;
    }

    [Benchmark(OperationsPerInvoke = Probes)]
    public int StringletKeyedDictionary()
    {
        int sum = 0;
        foreach (Stringlet p in _probes)
        {
            if (_stringletKeyed.TryGetValue(p, out int v)) sum += v;
        }

        return sum;
    }

    [Benchmark(OperationsPerInvoke = Probes)]
    public int StringletDictionaryLookup()
    {
        int sum = 0;
        foreach (Stringlet p in _probes)
        {
            if (_stringletDictionary.TryGetValue(p, out int v)) sum += v;
        }

        return sum;
    }

    [Benchmark(OperationsPerInvoke = Probes)]
    public int ExtensionThroughInterface()
    {
        int sum = 0;
        foreach (Stringlet p in _probes)
        {
            if (_asInterface.TryGetValue(p, out int v)) sum += v;
        }

        return sum;
    }
}
