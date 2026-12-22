using System;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Taking part of a view: <c>Substring</c>, <c>Left</c>, <c>Right</c>, <c>Before</c>/<c>BeforeLast</c> (which
/// <c>After</c>, <c>AfterLast</c> and the <c>Try</c> forms share), <c>Between</c>, <c>EnumerateBetween</c>,
/// <c>RemovePrefix</c>/<c>RemoveSuffix</c>, and the positional <c>Until</c>, <c>Through</c>, <c>GapTo</c>,
/// <c>Following</c>, <c>Preceding</c>. Most have no <c>string</c> member, so the baseline is the <c>IndexOf</c> and
/// <c>Substring</c> code that gives the same text: a view costs nothing where a substring copies.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletSliceReference
{
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;

    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _words = "", _end = "", _start = "", _prefix = "", _suffix = "", _upperPrefix = "", _upperSuffix = "";
    private string _bracket = "", _braces = "", _tags = "", _bracketList = "", _bracesList = "", _tagsList = "";
    private Stringlet _wordsView, _endView, _startView, _bracketView, _bracesView, _tagsView, _bracketListView, _bracesListView, _tagsListView;
    private string _source = "";
    private int _firstStart, _firstEnd, _secondStart, _secondEnd;
    private Stringlet _first, _second;

    [GlobalSetup]
    public void Setup()
    {
        string words = ReferenceInput.Words(Length);
        string end = ReferenceInput.EndingWith(words, ":x=>end"); // separators only near the end
        string start = ReferenceInput.StartingWith(words, "ab=>:y"); // separators only near the start
        string bracket = ReferenceInput.EndingWith(words, "[a]");
        string braces = ReferenceInput.EndingWith(words, "{{a}}");
        string tags = ReferenceInput.EndingWith(words, "<b>a</b>");
        _words = ReferenceInput.Copy(words);
        _end = ReferenceInput.Copy(end);
        _start = ReferenceInput.Copy(start);
        _bracket = ReferenceInput.Copy(bracket);
        _braces = ReferenceInput.Copy(braces);
        _tags = ReferenceInput.Copy(tags);
        _wordsView = ReferenceInput.View(words);
        _endView = ReferenceInput.View(end);
        _startView = ReferenceInput.View(start);
        _bracketView = ReferenceInput.View(bracket);
        _bracesView = ReferenceInput.View(braces);
        _tagsView = ReferenceInput.View(tags);

        _prefix = words.Substring(0, Length / 2);
        _suffix = words.Substring(Length / 2);
        _upperPrefix = ReferenceInput.Upper(_prefix);
        _upperSuffix = ReferenceInput.Upper(_suffix);

        // Every word wrapped in delimiters, cut to Length: "[ab] [cdef] [g".
        string bracketList = Wrap(words, "[", "]"), bracesList = Wrap(words, "{{", "}}"), tagsList = Wrap(words, "<b>", "</b>");
        _bracketList = ReferenceInput.Copy(bracketList);
        _bracesList = ReferenceInput.Copy(bracesList);
        _tagsList = ReferenceInput.Copy(tagsList);
        _bracketListView = ReferenceInput.View(bracketList);
        _bracesListView = ReferenceInput.View(bracesList);
        _tagsListView = ReferenceInput.View(tagsList);

        // Two views of one string, a quarter in from each end, for the positional members.
        _source = ReferenceInput.Copy(words);
        _firstStart = 1;
        _firstEnd = Length / 4;
        _secondStart = Length - Length / 4;
        _secondEnd = Length - 1;
        _first = new Stringlet(_source, _firstStart, _firstEnd - _firstStart);
        _second = new Stringlet(_source, _secondStart, _secondEnd - _secondStart);
    }

    private string Wrap(string words, string left, string right) =>
        string.Join(" ", Array.ConvertAll(words.Split(' '), w => left + w + right)).Substring(0, Length);

    [Benchmark] public string Substring_string() => _words.Substring(Length / 4, Length / 2);
    [Benchmark] public Stringlet Substring_Stringlet() => _wordsView.Substring(Length / 4, Length / 2);
    [Benchmark] public string Left_string() => _words.Substring(0, Length / 2);
    [Benchmark] public Stringlet Left_Stringlet() => _wordsView.Left(Length / 2);
    [Benchmark] public string Right_string() => _words.Substring(_words.Length - Length / 2);
    [Benchmark] public Stringlet Right_Stringlet() => _wordsView.Right(Length / 2);

    [Benchmark] public string Before_string() { int i = _end.IndexOf(':'); return i < 0 ? _end : _end.Substring(0, i); }
    [Benchmark] public Stringlet Before_Stringlet() => _endView.Before(':');
    [Benchmark] public string Before_String_string() { int i = _end.IndexOf("=>", StringComparison.Ordinal); return i < 0 ? _end : _end.Substring(0, i); }
    [Benchmark] public Stringlet Before_String_Stringlet() => _endView.Before("=>");
    [Benchmark] public string Before_IgnoreCase_string() { int i = _end.IndexOf("=>END", IgnoreCase); return i < 0 ? _end : _end.Substring(0, i); }
    [Benchmark] public Stringlet Before_IgnoreCase_Stringlet() => _endView.Before("=>END", IgnoreCase);

    [Benchmark] public string BeforeLast_string() { int i = _start.LastIndexOf(':'); return i < 0 ? _start : _start.Substring(0, i); }
    [Benchmark] public Stringlet BeforeLast_Stringlet() => _startView.BeforeLast(':');
    [Benchmark] public string BeforeLast_String_string() { int i = _start.LastIndexOf("=>", StringComparison.Ordinal); return i < 0 ? _start : _start.Substring(0, i); }
    [Benchmark] public Stringlet BeforeLast_String_Stringlet() => _startView.BeforeLast("=>");
    [Benchmark] public string BeforeLast_IgnoreCase_string() { int i = _start.LastIndexOf("AB=>", IgnoreCase); return i < 0 ? _start : _start.Substring(0, i); }
    [Benchmark] public Stringlet BeforeLast_IgnoreCase_Stringlet() => _startView.BeforeLast("AB=>", IgnoreCase);

    [Benchmark] public string Between_string() => Between(_bracket, "[", "]", StringComparison.Ordinal);
    [Benchmark] public Stringlet Between_Stringlet() => _bracketView.Between('[', ']');
    [Benchmark] public string Between_String_string() => Between(_braces, "{{", "}}", StringComparison.Ordinal);
    [Benchmark] public Stringlet Between_String_Stringlet() => _bracesView.Between("{{", "}}");
    [Benchmark] public string Between_IgnoreCase_string() => Between(_tags, "<B>", "</B>", IgnoreCase);
    [Benchmark] public Stringlet Between_IgnoreCase_Stringlet() => _tagsView.Between("<B>", "</B>", IgnoreCase);

    /// <summary>The <c>string</c> code for <c>Between</c>: the text after the first left delimiter, up to the next right one.</summary>
    private static string Between(string s, string left, string right, StringComparison comparison)
    {
        int i = s.IndexOf(left, comparison);
        if (i < 0) return "";
        int from = i + left.Length;
        int j = s.IndexOf(right, from, comparison);
        return j < 0 ? "" : s.Substring(from, j - from);
    }

    [Benchmark] public int EnumerateBetween_string() => EnumerateBetween(_bracketList, "[", "]", StringComparison.Ordinal);
    [Benchmark] public int EnumerateBetween_Stringlet() { int sum = 0; foreach (Stringlet s in _bracketListView.EnumerateBetween('[', ']')) sum += s.Length + 1; return sum; }
    [Benchmark] public int EnumerateBetween_String_string() => EnumerateBetween(_bracesList, "{{", "}}", StringComparison.Ordinal);
    [Benchmark] public int EnumerateBetween_String_Stringlet() { int sum = 0; foreach (Stringlet s in _bracesListView.EnumerateBetween("{{", "}}")) sum += s.Length + 1; return sum; }
    [Benchmark] public int EnumerateBetween_IgnoreCase_string() => EnumerateBetween(_tagsList, "<B>", "</B>", IgnoreCase);
    [Benchmark] public int EnumerateBetween_IgnoreCase_Stringlet() { int sum = 0; foreach (Stringlet s in _tagsListView.EnumerateBetween("<B>", "</B>", IgnoreCase)) sum += s.Length + 1; return sum; }

    /// <summary>The <c>string</c> loop for <c>EnumerateBetween</c>: each delimited substring, resuming after its right delimiter.</summary>
    private static int EnumerateBetween(string s, string left, string right, StringComparison comparison)
    {
        int sum = 0, at = 0;
        while (true)
        {
            int i = s.IndexOf(left, at, comparison);
            if (i < 0) return sum;
            int from = i + left.Length;
            int j = s.IndexOf(right, from, comparison);
            if (j < 0) return sum;
            sum += s.Substring(from, j - from).Length + 1;
            at = j + right.Length;
        }
    }

    [Benchmark] public string RemovePrefix_string() => _words.StartsWith(_prefix, StringComparison.Ordinal) ? _words.Substring(_prefix.Length) : _words;
    [Benchmark] public Stringlet RemovePrefix_Stringlet() => _wordsView.RemovePrefix(_prefix);
    [Benchmark] public string RemovePrefix_IgnoreCase_string() => _words.StartsWith(_upperPrefix, IgnoreCase) ? _words.Substring(_upperPrefix.Length) : _words;
    [Benchmark] public Stringlet RemovePrefix_IgnoreCase_Stringlet() => _wordsView.RemovePrefix(_upperPrefix, IgnoreCase);
    [Benchmark] public string RemoveSuffix_string() => _words.EndsWith(_suffix, StringComparison.Ordinal) ? _words.Substring(0, _words.Length - _suffix.Length) : _words;
    [Benchmark] public Stringlet RemoveSuffix_Stringlet() => _wordsView.RemoveSuffix(_suffix);
    [Benchmark] public string RemoveSuffix_IgnoreCase_string() => _words.EndsWith(_upperSuffix, IgnoreCase) ? _words.Substring(0, _words.Length - _upperSuffix.Length) : _words;
    [Benchmark] public Stringlet RemoveSuffix_IgnoreCase_Stringlet() => _wordsView.RemoveSuffix(_upperSuffix, IgnoreCase);

    // Positional: two parts of one string, the first ending before the second starts.
    [Benchmark] public string Until_string() => _source.Substring(_firstStart, _secondStart - _firstStart);
    [Benchmark] public Stringlet Until_Stringlet() => _first.Until(_second);
    [Benchmark] public string Through_string() => _source.Substring(_firstStart, _secondEnd - _firstStart);
    [Benchmark] public Stringlet Through_Stringlet() => _first.Through(_second);
    [Benchmark] public string GapTo_string() => _source.Substring(_firstEnd, _secondStart - _firstEnd);
    [Benchmark] public Stringlet GapTo_Stringlet() => _first.GapTo(_second);
    [Benchmark] public string Following_string() => _source.Substring(_firstEnd);
    [Benchmark] public Stringlet Following_Stringlet() => _first.Following;
    [Benchmark] public string Preceding_string() => _source.Substring(0, _secondStart);
    [Benchmark] public Stringlet Preceding_Stringlet() => _second.Preceding;
}
