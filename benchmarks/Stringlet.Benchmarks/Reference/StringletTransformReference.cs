using System;
using System.Text;
using System.Text.RegularExpressions;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Members that return new text or copy it out: trimming, padding, <c>Insert</c>, <c>Remove</c>, <c>Replace</c>,
/// <c>Normalize</c>, <c>ToString</c>, <c>ToCharArray</c>, <c>CopyTo</c>, <c>Concat</c>, <c>Join</c>, <c>Format</c>,
/// <c>Create</c>, enumerating characters, runes and regex matches. A Stringlet that changes nothing returns itself; these
/// inputs always change something, so both sides build new text.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletTransformReference
{
    private static readonly Regex WordStarts = new(@"\b\w", RegexOptions.CultureInvariant);
    private static readonly object Argument = 42;

    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _words = "", _padded = "", _starred = "", _decomposed = "", _format = "", _half1 = "", _half2 = "", _source = "";
    private string[] _parts = [];
    private Stringlet _wordsView, _paddedView, _starredView, _decomposedView, _formatView, _half1View, _half2View;
    private Stringlet[] _partViews = [];
    private ReadOnlyMemory<char> _memory;
    private char[] _buffer = [];

    [GlobalSetup]
    public void Setup()
    {
        string words = ReferenceInput.Words(Length);
        string padded = "  " + words.Substring(2, Length - 4) + "  ";
        string starred = "**" + words.Substring(2, Length - 4) + "**";
        string decomposed = ReferenceInput.EndingWith(words, "e\u0301"); // composes to é under NFC
        string format = ReferenceInput.EndingWith(words, "{0}");
        _words = ReferenceInput.Copy(words);
        _padded = ReferenceInput.Copy(padded);
        _starred = ReferenceInput.Copy(starred);
        _decomposed = ReferenceInput.Copy(decomposed);
        _format = ReferenceInput.Copy(format);
        _wordsView = ReferenceInput.View(words);
        _paddedView = ReferenceInput.View(padded);
        _starredView = ReferenceInput.View(starred);
        _decomposedView = ReferenceInput.View(decomposed);
        _formatView = ReferenceInput.View(format);

        _half1 = words.Substring(0, Length / 2);
        _half2 = words.Substring(Length / 2);
        _half1View = ReferenceInput.View(_half1);
        _half2View = ReferenceInput.View(_half2);
        int q = Length / 4;
        _parts = [words.Substring(0, q), words.Substring(q, q), words.Substring(2 * q, q), words.Substring(3 * q)];
        _partViews = Array.ConvertAll(_parts, ReferenceInput.View);

        _source = "<<" + words + ">>";
        _memory = _source.AsMemory(2, Length);
        _buffer = new char[Length];
    }

    [Benchmark] public string Trim_string() => _padded.Trim();
    [Benchmark] public Stringlet Trim_Stringlet() => _paddedView.Trim();
    [Benchmark] public string Trim_Char_string() => _starred.Trim('*');
    [Benchmark] public Stringlet Trim_Char_Stringlet() => _starredView.Trim('*');
    [Benchmark] public string TrimStart_string() => _padded.TrimStart();
    [Benchmark] public Stringlet TrimStart_Stringlet() => _paddedView.TrimStart();
    [Benchmark] public string TrimEnd_string() => _padded.TrimEnd();
    [Benchmark] public Stringlet TrimEnd_Stringlet() => _paddedView.TrimEnd();

    [Benchmark] public string PadLeft_string() => _words.PadLeft(Length + 8);
    [Benchmark] public Stringlet PadLeft_Stringlet() => _wordsView.PadLeft(Length + 8);
    [Benchmark] public string PadRight_string() => _words.PadRight(Length + 8);
    [Benchmark] public Stringlet PadRight_Stringlet() => _wordsView.PadRight(Length + 8);

    [Benchmark] public string Insert_string() => _words.Insert(Length / 2, "-ins-");
    [Benchmark] public Stringlet Insert_Stringlet() => _wordsView.Insert(Length / 2, "-ins-");
    [Benchmark] public string Remove_string() => _words.Remove(Length / 4, Length / 2);
    [Benchmark] public Stringlet Remove_Stringlet() => _wordsView.Remove(Length / 4, Length / 2);

    [Benchmark] public string Replace_string() => _words.Replace(' ', '_');
    [Benchmark] public Stringlet Replace_Stringlet() => _wordsView.Replace(' ', '_');
    [Benchmark] public string Replace_String_string() => _words.Replace(" ", ", ");
    [Benchmark] public Stringlet Replace_String_Stringlet() => _wordsView.Replace(" ", ", ");
#if NETFRAMEWORK
    [Benchmark] public string Replace_IgnoreCase_string() => Regex.Replace(_words, "E", "3", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
#else
    [Benchmark] public string Replace_IgnoreCase_string() => _words.Replace("E", "3", StringComparison.OrdinalIgnoreCase);
#endif
    [Benchmark] public Stringlet Replace_IgnoreCase_Stringlet() => _wordsView.Replace("E", "3", StringComparison.OrdinalIgnoreCase);

    [Benchmark] public string Normalize_string() => _words.Normalize();
    [Benchmark] public Stringlet Normalize_Stringlet() => _wordsView.Normalize();
    [Benchmark] public string Normalize_NonAscii_string() => _decomposed.Normalize();
    [Benchmark] public Stringlet Normalize_NonAscii_Stringlet() => _decomposedView.Normalize();
    [Benchmark] public bool IsNormalized_string() => _words.IsNormalized();
    [Benchmark] public bool IsNormalized_Stringlet() => _wordsView.IsNormalized();
    [Benchmark] public bool IsNormalized_NonAscii_string() => _decomposed.IsNormalized();
    [Benchmark] public bool IsNormalized_NonAscii_Stringlet() => _decomposedView.IsNormalized();

    /// <summary>Copying the view out of its longer source; the <c>string</c> way is <c>Substring</c>.</summary>
    [Benchmark] public string ToString_string() => _source.Substring(2, Length);
    [Benchmark] public string ToString_Stringlet() => _wordsView.ToString();
    [Benchmark] public string ToString_Casing_string() => _source.Substring(2, Length).ToUpperInvariant();
    [Benchmark] public string ToString_Casing_Stringlet() => _wordsView.ToString(Casing.UpperInvariant);
    [Benchmark] public char[] ToCharArray_string() => _words.ToCharArray();
    [Benchmark] public char[] ToCharArray_Stringlet() => _wordsView.ToCharArray();
    [Benchmark] public char CopyTo_string() { _words.AsSpan().CopyTo(_buffer); return _buffer[Length - 1]; }
    [Benchmark] public char CopyTo_Stringlet() { _wordsView.CopyTo(_buffer); return _buffer[Length - 1]; }

    [Benchmark] public string Concat_string() => string.Concat(_half1, _half2);
    [Benchmark] public Stringlet Concat_Stringlet() => Stringlet.Concat(_half1View, _half2View);
    [Benchmark] public string Join_string() => string.Join(", ", _parts);
    [Benchmark] public Stringlet Join_Stringlet() => Stringlet.Join(", ", _partViews);
    [Benchmark] public string Format_string() => string.Format(_format, Argument);
    [Benchmark] public Stringlet Format_Stringlet() => Stringlet.Format(_formatView, Argument);
    [Benchmark] public string Create_string() => _memory.ToString();
    [Benchmark] public Stringlet Create_Stringlet() => Stringlet.Create(_memory);

    [Benchmark] public int GetEnumerator_string() { int sum = 0; foreach (char c in _words) sum += c; return sum; }
    [Benchmark] public int GetEnumerator_Stringlet() { int sum = 0; foreach (char c in _wordsView) sum += c; return sum; }
#if NET
    [Benchmark] public int EnumerateRunes_string() { int sum = 0; foreach (Rune r in _words.EnumerateRunes()) sum += r.Value; return sum; }
    [Benchmark] public int EnumerateRunes_Stringlet() { int sum = 0; foreach (Rune r in _wordsView.EnumerateRunes()) sum += r.Value; return sum; }
    [Benchmark] public int EnumerateMatches_string() { int n = 0; foreach (ValueMatch m in WordStarts.EnumerateMatches(_words)) n += m.Length + 1; return n; }
#else
    [Benchmark] public int EnumerateMatches_string() { int n = 0; foreach (Match m in WordStarts.Matches(_words)) n += m.Length + 1; return n; }
#endif
    [Benchmark] public int EnumerateMatches_Stringlet() { int n = 0; foreach (Stringlet m in _wordsView.EnumerateMatches(WordStarts)) n += m.Length + 1; return n; }
}
