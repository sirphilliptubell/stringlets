using System;
using System.Collections.Generic;
using System.IO;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Per-character work on many short and medium slices (spec: stringlet-benchmarks, "Per-character operations on .NET
/// Framework stay close to string"; change netframework-fast-path). Meant for .NET Framework 4.8, where the
/// netstandard2.0 build reads spans through System.Memory's portable span; .NET 10 is the control. Each Stringlet row
/// has its <c>string</c> counterpart over the same tokens, held as strings that already exist.
/// Inputs: the words of the first 200,000 characters of Moby-Dick (about 36k short tokens), and the lines of
/// <c>data/source-sample.txt</c> (14.5k lines of indented C#). Each benchmark runs once over every token.
/// </summary>
[MemoryDiagnoser]
public class NetFrameworkHashingBenchmarks
{
    [Params("words", "lines")]
    public string Tokens { get; set; } = "words";

    private Stringlet[] _slices = [];
    private string[] _strings = [];
    private string[] _copies = [];
    private Dictionary<string, int> _stringDictionary = new();
    private Dictionary<Stringlet, int> _stringletKeyedDictionary = new();
    private StringletDictionary<int> _stringletDictionary = new();

    [GlobalSetup]
    public void Setup()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "data");
        var slices = new List<Stringlet>();
        if (Tokens == "words")
        {
            string text = File.ReadAllText(Path.Combine(directory, "moby-dick.txt")).Substring(0, 200_000);
            int start = -1;
            for (int i = 0; i <= text.Length; i++)
            {
                bool letter = i < text.Length && char.IsLetter(text[i]);
                if (letter && start < 0) start = i;
                else if (!letter && start >= 0)
                {
                    slices.Add(new Stringlet(text, start, i - start));
                    start = -1;
                }
            }
        }
        else
        {
            string text = File.ReadAllText(Path.Combine(directory, "source-sample.txt"));
            foreach (Stringlet line in new Stringlet(text).EnumerateLines()) slices.Add(line);
        }

        _slices = slices.ToArray();
        _strings = Array.ConvertAll(_slices, s => s.ToString());
        _copies = Array.ConvertAll(_strings, s => new string(s.ToCharArray()));
        _stringDictionary = new Dictionary<string, int>(StringComparer.Ordinal);
        _stringletKeyedDictionary = new Dictionary<Stringlet, int>();
        _stringletDictionary = new StringletDictionary<int>();
        foreach (Stringlet slice in _slices)
        {
            if (_stringletDictionary.TryAdd(slice, _stringletDictionary.Count))
            {
                _stringDictionary.Add(slice.ToString(), _stringDictionary.Count);
                _stringletKeyedDictionary.Add(slice, _stringletKeyedDictionary.Count);
            }
        }
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Hash")]
    public int GetHashCode_string()
    {
        int h = 0;
        foreach (string s in _strings) h ^= s.GetHashCode();
        return h;
    }

    [Benchmark]
    [BenchmarkCategory("Hash")]
    public int GetHashCode_Stringlet()
    {
        int h = 0;
        foreach (Stringlet s in _slices) h ^= s.GetHashCode();
        return h;
    }

    [Benchmark]
    [BenchmarkCategory("Equals")]
    public int Equals_string()
    {
        int n = 0;
        for (int i = 0; i < _strings.Length; i++) if (string.Equals(_strings[i], _copies[i])) n++;
        return n;
    }

    [Benchmark]
    [BenchmarkCategory("Equals")]
    public int Equals_Stringlet()
    {
        int n = 0;
        for (int i = 0; i < _slices.Length; i++) if (_slices[i].Equals(_copies[i])) n++;
        return n;
    }

    [Benchmark]
    [BenchmarkCategory("Trim")]
    public int Trim_string()
    {
        int n = 0;
        foreach (string s in _strings) n += s.Trim().Length;
        return n;
    }

    [Benchmark]
    [BenchmarkCategory("Trim")]
    public int Trim_Stringlet()
    {
        int n = 0;
        foreach (Stringlet s in _slices) n += s.Trim().Length;
        return n;
    }

    [Benchmark]
    [BenchmarkCategory("Lookup")]
    public int Lookup_DictionaryOfString()
    {
        int n = 0;
        foreach (string s in _strings) if (_stringDictionary.TryGetValue(s, out _)) n++;
        return n;
    }

    [Benchmark]
    [BenchmarkCategory("Lookup")]
    public int Lookup_StringletDictionary()
    {
        int n = 0;
        foreach (Stringlet s in _slices) if (_stringletDictionary.TryGetValue(s, out _)) n++;
        return n;
    }

    [Benchmark]
    [BenchmarkCategory("Lookup")]
    public int Lookup_DictionaryOfStringlet()
    {
        int n = 0;
        foreach (Stringlet s in _slices) if (_stringletKeyedDictionary.TryGetValue(s, out _)) n++;
        return n;
    }
}
