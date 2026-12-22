using System;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Comparing and hashing views: <c>Equals</c>, <c>Compare</c>, <c>CompareOrdinal</c>, <c>CompareTo</c>,
/// <c>GetHashCode</c>, <c>IsNullOrWhiteSpace</c>. Equal operands are different strings with the same characters, so
/// equality compares every character; unequal ones differ only in the last character. Comparison results are reduced to
/// their sign, which is all either type promises.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletEqualityReference
{
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;

    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _a = "", _b = "", _c = "", _upper = "", _nonAscii = "", _nonAsciiUpper = "", _spaces = "";
    private Stringlet _aView, _bView, _cView, _upperView, _nonAsciiView, _nonAsciiUpperView, _spacesView;

    [GlobalSetup]
    public void Setup()
    {
        string words = ReferenceInput.Words(Length);
        string other = ReferenceInput.EndingWith(words, "~"); // differs from words in the last character only
        string nonAscii = ReferenceInput.NonAscii(words);
        string spaces = new string(' ', Length);
        _a = ReferenceInput.Copy(words);
        _b = ReferenceInput.Copy(words);
        _c = ReferenceInput.Copy(other);
        _upper = ReferenceInput.Upper(words);
        _nonAscii = ReferenceInput.Copy(nonAscii);
        _nonAsciiUpper = ReferenceInput.Upper(nonAscii);
        _spaces = ReferenceInput.Copy(spaces);
        _aView = ReferenceInput.View(words);
        _bView = ReferenceInput.View(words);
        _cView = ReferenceInput.View(other);
        _upperView = ReferenceInput.View(_upper);
        _nonAsciiView = ReferenceInput.View(nonAscii);
        _nonAsciiUpperView = ReferenceInput.View(_nonAsciiUpper);
        _spacesView = ReferenceInput.View(spaces);
    }

    [Benchmark] public bool Equals_string() => _a.Equals(_b);
    [Benchmark] public bool Equals_Stringlet() => _aView.Equals(_bView);
    [Benchmark] public bool Equals_IgnoreCase_string() => _a.Equals(_upper, IgnoreCase);
    [Benchmark] public bool Equals_IgnoreCase_Stringlet() => _aView.Equals(_upperView, IgnoreCase);
    [Benchmark] public bool Equals_IgnoreCase_NonAscii_string() => _nonAscii.Equals(_nonAsciiUpper, IgnoreCase);
    [Benchmark] public bool Equals_IgnoreCase_NonAscii_Stringlet() => _nonAsciiView.Equals(_nonAsciiUpperView, IgnoreCase);

    [Benchmark] public int Compare_string() => Math.Sign(string.Compare(_a, _c));
    [Benchmark] public int Compare_Stringlet() => Math.Sign(Stringlet.Compare(_aView, _cView));
    [Benchmark] public int Compare_IgnoreCase_string() => Math.Sign(string.Compare(_a, _upper, IgnoreCase));
    [Benchmark] public int Compare_IgnoreCase_Stringlet() => Math.Sign(Stringlet.Compare(_aView, _upperView, IgnoreCase));
    [Benchmark] public int CompareOrdinal_string() => Math.Sign(string.CompareOrdinal(_a, _c));
    [Benchmark] public int CompareOrdinal_Stringlet() => Math.Sign(Stringlet.CompareOrdinal(_aView, _cView));
    [Benchmark] public int CompareTo_string() => Math.Sign(_a.CompareTo(_c));
    [Benchmark] public int CompareTo_Stringlet() => Math.Sign(_aView.CompareTo(_cView));

    [Benchmark] public int GetHashCode_string() => _a.GetHashCode();
    [Benchmark] public int GetHashCode_Stringlet() => _aView.GetHashCode();
#if NETFRAMEWORK
    [Benchmark] public int GetHashCode_IgnoreCase_string() => StringComparer.OrdinalIgnoreCase.GetHashCode(_a);
    [Benchmark] public int GetHashCode_IgnoreCase_NonAscii_string() => StringComparer.OrdinalIgnoreCase.GetHashCode(_nonAscii);
#else
    [Benchmark] public int GetHashCode_IgnoreCase_string() => _a.GetHashCode(IgnoreCase);
    [Benchmark] public int GetHashCode_IgnoreCase_NonAscii_string() => _nonAscii.GetHashCode(IgnoreCase);
#endif
    [Benchmark] public int GetHashCode_IgnoreCase_Stringlet() => _aView.GetHashCode(IgnoreCase);
    [Benchmark] public int GetHashCode_IgnoreCase_NonAscii_Stringlet() => _nonAsciiView.GetHashCode(IgnoreCase);

    [Benchmark] public bool IsNullOrWhiteSpace_string() => string.IsNullOrWhiteSpace(_spaces);
    [Benchmark] public bool IsNullOrWhiteSpace_Stringlet() => Stringlet.IsNullOrWhiteSpace(_spacesView);
}
