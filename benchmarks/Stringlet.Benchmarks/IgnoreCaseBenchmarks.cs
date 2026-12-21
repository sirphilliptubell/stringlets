using System;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Ordinal ignore-case members and ordinal <c>LastIndexOf</c> on ASCII slices. Meant for .NET Framework 4.8, where the
/// package's netstandard2.0 build answers them in place (change allocation-free-ignore-case-netstandard). Three columns
/// per member: the <c>string</c> method on strings that already exist (the ADR 0002 counterpart), the Stringlet member,
/// and <c>ToString()</c> then the <c>string</c> method, which is what the netstandard2.0 build did before.
/// </summary>
[MemoryDiagnoser]
public class IgnoreCaseBenchmarks
{
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;

    [Params(8, 32, 256)]
    public int Length { get; set; }

    private Stringlet _a, _b, _nonAsciiA, _nonAsciiB;
    private string _aStr = "", _bStr = "", _nonAsciiAStr = "", _nonAsciiBStr = "";
    private string _prefix = "", _tail = "", _head = "";

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        char[] text = new char[Length];
        for (int i = 0; i < text.Length; i++)
        {
            int k = random.Next(30);
            text[i] = k < 26 ? (char)('a' + k) : " -/:"[k - 26];
        }
        string lower = new(text);
        string upper = lower.ToUpperInvariant();

        // Slices from the middle of longer strings, as a parser has them.
        _a = new Stringlet("<<" + lower + ">>", 2, Length);
        _b = new Stringlet("[" + upper + "]", 1, Length);
        _aStr = _a.ToString();
        _bStr = _b.ToString();

        // The worst case for the fallback: equal up to a non-ASCII character in the last position.
        string accented = lower.Substring(0, Length - 1) + "\u00E9";
        _nonAsciiA = new Stringlet("<<" + accented + ">>", 2, Length);
        _nonAsciiB = new Stringlet("[" + accented.ToUpperInvariant() + "]", 1, Length);
        _nonAsciiAStr = _nonAsciiA.ToString();
        _nonAsciiBStr = _nonAsciiB.ToString();

        _prefix = upper.Substring(0, Length / 2);
        _tail = upper.Substring(Length - 4); // found at the end: IndexOf scans the whole slice
        _head = lower.Substring(0, 4); // found at the start: LastIndexOf scans the whole slice
    }

    [Benchmark] public bool Equals_string() => _aStr.Equals(_bStr, IgnoreCase);
    [Benchmark] public bool Equals_Stringlet() => _a.Equals(_b, IgnoreCase);
    [Benchmark] public bool Equals_ToString() => string.Equals(_a.ToString(), _b.ToString(), IgnoreCase);

    [Benchmark] public bool Equals_NonAsciiAtEnd_string() => _nonAsciiAStr.Equals(_nonAsciiBStr, IgnoreCase);
    [Benchmark] public bool Equals_NonAsciiAtEnd_Stringlet() => _nonAsciiA.Equals(_nonAsciiB, IgnoreCase);
    [Benchmark] public bool Equals_NonAsciiAtEnd_ToString() => string.Equals(_nonAsciiA.ToString(), _nonAsciiB.ToString(), IgnoreCase);

    [Benchmark] public int Compare_string() => string.Compare(_aStr, _bStr, IgnoreCase);
    [Benchmark] public int Compare_Stringlet() => Stringlet.Compare(_a, _b, IgnoreCase);
    [Benchmark] public int Compare_ToString() => string.Compare(_a.ToString(), _b.ToString(), IgnoreCase);

    [Benchmark] public bool StartsWith_string() => _aStr.StartsWith(_prefix, IgnoreCase);
    [Benchmark] public bool StartsWith_Stringlet() => _a.StartsWith(_prefix, IgnoreCase);
    [Benchmark] public bool StartsWith_ToString() => _a.ToString().StartsWith(_prefix, IgnoreCase);

    [Benchmark] public int IndexOf_string() => _aStr.IndexOf(_tail, IgnoreCase);
    [Benchmark] public int IndexOf_Stringlet() => _a.IndexOf(_tail, IgnoreCase);
    [Benchmark] public int IndexOf_ToString() => _a.ToString().IndexOf(_tail, IgnoreCase);

    [Benchmark] public int LastIndexOfOrdinal_string() => _aStr.LastIndexOf(_head, StringComparison.Ordinal);
    [Benchmark] public int LastIndexOfOrdinal_Stringlet() => _a.LastIndexOf(_head, StringComparison.Ordinal);
    [Benchmark] public int LastIndexOfOrdinal_ToString() => _a.ToString().LastIndexOf(_head, StringComparison.Ordinal);
}
