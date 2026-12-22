using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Splitting a view and reading lines: <c>Split</c>, <c>EnumerateSplit</c>, <c>EnumerateLines</c>, <c>ReadLines</c>,
/// <c>ReadLinesAsync</c>, <c>GetLineIndex</c>, <c>GetLinePosition</c>, <c>ReplaceLineEndings</c>. Words have a separator
/// about every seven characters; lines are the same words, one per line. Enumerations return the number of parts plus
/// their total length, so both sides do the same work with what they get.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletSplitReference
{
    private static readonly char[] SpaceOrComma = [' ', ','];
    private static readonly string[] CommaSpace = [", "];
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    [Params(8, 32, 256)]
    public int Length { get; set; }

    private string _words = "", _commas = "", _lines = "", _mixedEndings = "";
    private Stringlet _wordsView, _commasView, _linesView, _mixedEndingsView;
    private int _lastLineStart;
    private Stringlet _lastLine;

    [GlobalSetup]
    public void Setup()
    {
        string words = ReferenceInput.Words(Length);
        string commas = words.Replace(" ", ", ");
        commas = commas.Substring(0, Length);
        string lines = words.Replace(' ', '\n');
        string mixed = MixEndings(lines);
        _words = ReferenceInput.Copy(words);
        _commas = ReferenceInput.Copy(commas);
        _lines = ReferenceInput.Copy(lines);
        _mixedEndings = ReferenceInput.Copy(mixed);
        _wordsView = ReferenceInput.View(words);
        _commasView = ReferenceInput.View(commas);
        _linesView = ReferenceInput.View(lines);
        _mixedEndingsView = ReferenceInput.View(mixed);

        // The last line, as a view of the whole text: its line number needs everything before it.
        _lastLineStart = lines.LastIndexOf('\n') + 1;
        _lastLine = new Stringlet(_lines, _lastLineStart, lines.Length - _lastLineStart);
    }

    /// <summary>Every other "\n" becomes "\r\n".</summary>
    private static string MixEndings(string lines)
    {
        var sb = new System.Text.StringBuilder(lines.Length * 2);
        bool crlf = false;
        foreach (char c in lines)
        {
            if (c == '\n') { if (crlf) sb.Append('\r'); crlf = !crlf; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    [Benchmark] public string[] Split_string() => _words.Split(' ');
    [Benchmark] public Stringlet[] Split_Stringlet() => _wordsView.Split(' ');
    [Benchmark] public string[] Split_String_string() => _commas.Split(CommaSpace, StringSplitOptions.None);
    [Benchmark] public Stringlet[] Split_String_Stringlet() => _commasView.Split(", ");
    [Benchmark] public string[] Split_AnyOf_string() => _commas.Split(SpaceOrComma);
    [Benchmark] public Stringlet[] Split_AnyOf_Stringlet() => _commasView.Split(SpaceOrComma);
    [Benchmark] public string[] Split_Regex_string() => Spaces.Split(_words);
    [Benchmark] public Stringlet[] Split_Regex_Stringlet() => _wordsView.Split(Spaces);

    [Benchmark] public int EnumerateSplit_string() { int sum = 0; foreach (string s in _words.Split(' ')) sum += s.Length + 1; return sum; }
    [Benchmark] public int EnumerateSplit_Stringlet() { int sum = 0; foreach (Stringlet s in _wordsView.EnumerateSplit(' ')) sum += s.Length + 1; return sum; }
    [Benchmark] public int EnumerateSplit_String_string() { int sum = 0; foreach (string s in _commas.Split(CommaSpace, StringSplitOptions.None)) sum += s.Length + 1; return sum; }
    [Benchmark] public int EnumerateSplit_String_Stringlet() { int sum = 0; foreach (Stringlet s in _commasView.EnumerateSplit(", ")) sum += s.Length + 1; return sum; }

#if NETFRAMEWORK
    [Benchmark]
    public int EnumerateLines_string()
    {
        int sum = 0;
        using var reader = new StringReader(_lines);
        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine()) sum += line.Length + 1;
        return sum;
    }
#else
    [Benchmark] public int EnumerateLines_string() { int sum = 0; foreach (ReadOnlySpan<char> line in _lines.AsSpan().EnumerateLines()) sum += line.Length + 1; return sum; }
#endif
    [Benchmark] public int EnumerateLines_Stringlet() { int sum = 0; foreach (Stringlet line in _linesView.EnumerateLines()) sum += line.Length + 1; return sum; }

    [Benchmark]
    public int ReadLines_string()
    {
        int sum = 0;
        using var reader = new StringReader(_lines);
        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine()) sum += line.Length + 1;
        return sum;
    }

    [Benchmark] public int ReadLines_Stringlet() { int sum = 0; foreach (Stringlet line in Stringlet.ReadLines(new StringReader(_lines))) sum += line.Length + 1; return sum; }

#if NET
    [Benchmark]
    public async Task<int> ReadLinesAsync_string()
    {
        int sum = 0;
        using var reader = new StringReader(_lines);
        for (string? line = await reader.ReadLineAsync().ConfigureAwait(false); line is not null; line = await reader.ReadLineAsync().ConfigureAwait(false)) sum += line.Length + 1;
        return sum;
    }

    [Benchmark]
    public async Task<int> ReadLinesAsync_Stringlet()
    {
        int sum = 0;
        await foreach (Stringlet line in Stringlet.ReadLinesAsync(new StringReader(_lines)).ConfigureAwait(false)) sum += line.Length + 1;
        return sum;
    }
#endif

    [Benchmark]
    public int GetLineIndex_string()
    {
        int lines = 0;
        for (int i = 0; i < _lastLineStart; i++) if (_lines[i] == '\n') lines++;
        return lines;
    }

    [Benchmark] public int GetLineIndex_Stringlet() => _lastLine.GetLineIndex();

    [Benchmark]
    public (int, int) GetLinePosition_string()
    {
        int lines = 0, lineStart = 0;
        for (int i = 0; i < _lastLineStart; i++) if (_lines[i] == '\n') { lines++; lineStart = i + 1; }
        return (lines, _lastLineStart - lineStart);
    }

    [Benchmark] public (int, int) GetLinePosition_Stringlet() => _lastLine.GetLinePosition();

#if NETFRAMEWORK
    [Benchmark] public string ReplaceLineEndings_string() => _mixedEndings.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
#else
    [Benchmark] public string ReplaceLineEndings_string() => _mixedEndings.ReplaceLineEndings();
#endif
    [Benchmark] public Stringlet ReplaceLineEndings_Stringlet() => _mixedEndingsView.ReplaceLineEndings();
}
