using System;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Searching a view: <c>IndexOf</c>, <c>LastIndexOf</c>, <c>IndexOfAny</c>, <c>Contains</c>, <c>StartsWith</c>,
/// <c>EndsWith</c>. Targets sit at the far end from where the search starts, so it scans the whole view. On .NET
/// Framework, where <c>string</c> lacks an overload (a <c>char</c> with a comparison, <c>Contains(char)</c>), the
/// baseline is the call you would write there instead.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletSearchReference
{
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;
    private static readonly char[] AnyOfEnd = ['#', '!'];
    private static readonly char[] AnyOfStart = ['%', '!'];

    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _end = "", _start = "", _nonAscii = "", _prefix = "", _suffix = "", _upperPrefix = "", _upperSuffix = "";
    private Stringlet _endView, _startView, _nonAsciiView, _prefixView, _suffixView, _upperPrefixView, _upperSuffixView;

    [GlobalSetup]
    public void Setup()
    {
        string words = ReferenceInput.Words(Length);
        string end = ReferenceInput.EndingWith(words, "#end"); // '#' and "#end" only at the end
        string start = ReferenceInput.StartingWith(words, "%beg"); // '%' and "%beg" only at the start
        string nonAscii = ReferenceInput.EndingWith(words, "#\u00E9nd");
        _end = ReferenceInput.Copy(end);
        _start = ReferenceInput.Copy(start);
        _nonAscii = ReferenceInput.Copy(nonAscii);
        _endView = ReferenceInput.View(end);
        _startView = ReferenceInput.View(start);
        _nonAsciiView = ReferenceInput.View(nonAscii);

        _prefix = words.Substring(0, Length / 2);
        _suffix = words.Substring(Length / 2);
        _upperPrefix = ReferenceInput.Upper(_prefix);
        _upperSuffix = ReferenceInput.Upper(_suffix);
        _prefixView = ReferenceInput.View(_prefix);
        _suffixView = ReferenceInput.View(_suffix);
        _upperPrefixView = ReferenceInput.View(_upperPrefix);
        _upperSuffixView = ReferenceInput.View(_upperSuffix);
        _words = ReferenceInput.Copy(words);
        _wordsView = ReferenceInput.View(words);
    }

    private string _words = "";
    private Stringlet _wordsView;

    [Benchmark] public int IndexOf_string() => _end.IndexOf('#');
    [Benchmark] public int IndexOf_Stringlet() => _endView.IndexOf('#');
    [Benchmark] public int IndexOf_String_string() => _end.IndexOf("#end", StringComparison.Ordinal);
    [Benchmark] public int IndexOf_String_Stringlet() => _endView.IndexOf("#end", StringComparison.Ordinal);
    [Benchmark] public int IndexOf_IgnoreCase_string() => _end.IndexOf("#END", IgnoreCase);
    [Benchmark] public int IndexOf_IgnoreCase_Stringlet() => _endView.IndexOf("#END", IgnoreCase);
    [Benchmark] public int IndexOf_IgnoreCase_NonAscii_string() => _nonAscii.IndexOf("#\u00C9ND", IgnoreCase);
    [Benchmark] public int IndexOf_IgnoreCase_NonAscii_Stringlet() => _nonAsciiView.IndexOf("#\u00C9ND", IgnoreCase);

    [Benchmark] public int LastIndexOf_string() => _start.LastIndexOf('%');
    [Benchmark] public int LastIndexOf_Stringlet() => _startView.LastIndexOf('%');
    [Benchmark] public int LastIndexOf_String_string() => _start.LastIndexOf("%beg", StringComparison.Ordinal);
    [Benchmark] public int LastIndexOf_String_Stringlet() => _startView.LastIndexOf("%beg", StringComparison.Ordinal);
    [Benchmark] public int LastIndexOf_IgnoreCase_string() => _start.LastIndexOf("%BEG", IgnoreCase);
    [Benchmark] public int LastIndexOf_IgnoreCase_Stringlet() => _startView.LastIndexOf("%BEG", IgnoreCase);

    [Benchmark] public int IndexOfAny_string() => _end.IndexOfAny(AnyOfEnd);
    [Benchmark] public int IndexOfAny_Stringlet() => _endView.IndexOfAny(AnyOfEnd);
    [Benchmark] public int LastIndexOfAny_string() => _start.LastIndexOfAny(AnyOfStart);
    [Benchmark] public int LastIndexOfAny_Stringlet() => _startView.LastIndexOfAny(AnyOfStart);

#if NETFRAMEWORK
    [Benchmark] public bool Contains_string() => _end.IndexOf('#') >= 0;
    [Benchmark] public bool Contains_IgnoreCase_string() => _end.IndexOf("#END", IgnoreCase) >= 0;
#else
    [Benchmark] public bool Contains_string() => _end.Contains('#');
    [Benchmark] public bool Contains_IgnoreCase_string() => _end.Contains("#END", IgnoreCase);
#endif
    [Benchmark] public bool Contains_Stringlet() => _endView.Contains('#');
    [Benchmark] public bool Contains_String_string() => _end.Contains("#end");
    [Benchmark] public bool Contains_String_Stringlet() => _endView.Contains("#end");
    [Benchmark] public bool Contains_IgnoreCase_Stringlet() => _endView.Contains("#END", IgnoreCase);

    [Benchmark] public bool StartsWith_string() => _words.StartsWith(_prefix, StringComparison.Ordinal);
    [Benchmark] public bool StartsWith_Stringlet() => _wordsView.StartsWith(_prefixView, StringComparison.Ordinal);
    [Benchmark] public bool StartsWith_IgnoreCase_string() => _words.StartsWith(_upperPrefix, IgnoreCase);
    [Benchmark] public bool StartsWith_IgnoreCase_Stringlet() => _wordsView.StartsWith(_upperPrefixView, IgnoreCase);

    [Benchmark] public bool EndsWith_string() => _words.EndsWith(_suffix, StringComparison.Ordinal);
    [Benchmark] public bool EndsWith_Stringlet() => _wordsView.EndsWith(_suffixView, StringComparison.Ordinal);
    [Benchmark] public bool EndsWith_IgnoreCase_string() => _words.EndsWith(_upperSuffix, IgnoreCase);
    [Benchmark] public bool EndsWith_IgnoreCase_Stringlet() => _wordsView.EndsWith(_upperSuffixView, IgnoreCase);
}
