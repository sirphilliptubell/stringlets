using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Case conversion of a view: <c>ToUpper</c>, <c>ToLower</c> (current culture), their invariant forms, and
/// <c>ToUpperOrdinal</c>/<c>ToLowerOrdinal</c>, whose baseline is the invariant conversion (<c>string</c> has ordinal ones
/// only from .NET 11). Every member also runs on text whose last character is <c>é</c>, which takes the non-ASCII path.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletCasingReference
{
    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _lower = "", _upper = "", _lowerNonAscii = "", _upperNonAscii = "";
    private Stringlet _lowerView, _upperView, _lowerNonAsciiView, _upperNonAsciiView;

    [GlobalSetup]
    public void Setup()
    {
        string lower = ReferenceInput.Words(Length);
        string lowerNonAscii = ReferenceInput.NonAscii(lower);
        _lower = ReferenceInput.Copy(lower);
        _upper = ReferenceInput.Upper(lower);
        _lowerNonAscii = ReferenceInput.Copy(lowerNonAscii);
        _upperNonAscii = ReferenceInput.Upper(lowerNonAscii);
        _lowerView = ReferenceInput.View(lower);
        _upperView = ReferenceInput.View(_upper);
        _lowerNonAsciiView = ReferenceInput.View(lowerNonAscii);
        _upperNonAsciiView = ReferenceInput.View(_upperNonAscii);
    }

    [Benchmark] public string ToUpper_string() => _lower.ToUpper();
    [Benchmark] public Stringlet ToUpper_Stringlet() => _lowerView.ToUpper();
    [Benchmark] public string ToUpper_NonAscii_string() => _lowerNonAscii.ToUpper();
    [Benchmark] public Stringlet ToUpper_NonAscii_Stringlet() => _lowerNonAsciiView.ToUpper();
    [Benchmark] public string ToLower_string() => _upper.ToLower();
    [Benchmark] public Stringlet ToLower_Stringlet() => _upperView.ToLower();
    [Benchmark] public string ToLower_NonAscii_string() => _upperNonAscii.ToLower();
    [Benchmark] public Stringlet ToLower_NonAscii_Stringlet() => _upperNonAsciiView.ToLower();

    [Benchmark] public string ToUpperInvariant_string() => _lower.ToUpperInvariant();
    [Benchmark] public Stringlet ToUpperInvariant_Stringlet() => _lowerView.ToUpperInvariant();
    [Benchmark] public string ToUpperInvariant_NonAscii_string() => _lowerNonAscii.ToUpperInvariant();
    [Benchmark] public Stringlet ToUpperInvariant_NonAscii_Stringlet() => _lowerNonAsciiView.ToUpperInvariant();
    [Benchmark] public string ToLowerInvariant_string() => _upper.ToLowerInvariant();
    [Benchmark] public Stringlet ToLowerInvariant_Stringlet() => _upperView.ToLowerInvariant();
    [Benchmark] public string ToLowerInvariant_NonAscii_string() => _upperNonAscii.ToLowerInvariant();
    [Benchmark] public Stringlet ToLowerInvariant_NonAscii_Stringlet() => _upperNonAsciiView.ToLowerInvariant();

    [Benchmark] public string ToUpperOrdinal_string() => _lower.ToUpperInvariant();
    [Benchmark] public Stringlet ToUpperOrdinal_Stringlet() => _lowerView.ToUpperOrdinal();
    [Benchmark] public string ToUpperOrdinal_NonAscii_string() => _lowerNonAscii.ToUpperInvariant();
    [Benchmark] public Stringlet ToUpperOrdinal_NonAscii_Stringlet() => _lowerNonAsciiView.ToUpperOrdinal();
    [Benchmark] public string ToLowerOrdinal_string() => _upper.ToLowerInvariant();
    [Benchmark] public Stringlet ToLowerOrdinal_Stringlet() => _upperView.ToLowerOrdinal();
    [Benchmark] public string ToLowerOrdinal_NonAscii_string() => _upperNonAscii.ToLowerInvariant();
    [Benchmark] public Stringlet ToLowerOrdinal_NonAscii_Stringlet() => _upperNonAsciiView.ToLowerOrdinal();
}
