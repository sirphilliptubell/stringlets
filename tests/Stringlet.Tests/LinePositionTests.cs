using System.Collections.Generic;
using System.IO;
using CsCheck;

namespace Stringlets.Tests;

/// <summary>GetLineIndex and GetLinePosition (spec: source-navigation).</summary>
public class LinePositionTests
{
    private static Stringlet At(string source, int start, int length = 1) => new(source, start, length);

    [Test]
    public async Task OneLinePerSlice()
    {
        const string source = "a\nb\nc";
        await Assert.That(At(source, 0).GetLineIndex()).IsEqualTo(0);
        await Assert.That(At(source, 2).GetLineIndex()).IsEqualTo(1);
        await Assert.That(At(source, 4).GetLineIndex()).IsEqualTo(2);
    }

    [Test]
    public async Task LineBreakKinds()
    {
        await Assert.That(At("a\r\nb\r\nc", 6).GetLineIndex()).IsEqualTo(2);
        await Assert.That(At("a\rb\rc", 4).GetLineIndex()).IsEqualTo(2);
        await Assert.That(At("\n\n\nx", 3).GetLineIndex()).IsEqualTo(3);
        await Assert.That(At("a\n\rb", 3).GetLineIndex()).IsEqualTo(2); // \n then \r: two breaks
    }

    [Test]
    public async Task StartBetweenCarriageReturnAndLineFeed()
    {
        Stringlet s = At("a\r\nb", 2);
        await Assert.That(s.GetLineIndex()).IsEqualTo(0);
        await Assert.That(s.GetLinePosition()).IsEqualTo((0, 2));
    }

    [Test]
    public async Task LineAndColumn()
    {
        const string source = "ok\nthis is bad";
        Stringlet token = At(source, source.IndexOf("bad", StringComparison.Ordinal), 3);
        var (line, column) = token.GetLinePosition();
        await Assert.That((line, column)).IsEqualTo((1, 8));
        await Assert.That(token.GetLinePosition().LineIndex).IsEqualTo(token.GetLineIndex());
        await Assert.That(At(source, 3).GetLinePosition().ColumnIndex).IsEqualTo(0);
        await Assert.That(At(source, 0).GetLinePosition()).IsEqualTo((0, 0));
    }

    [Test]
    public async Task WithoutSurroundingText()
    {
        await Assert.That(default(Stringlet).GetLinePosition()).IsEqualTo((0, 0));
        await Assert.That(default(Stringlet).GetLineIndex()).IsEqualTo(0);
        Stringlet slice = At("1\n2\n3\nfourth", 6, 6);
        await Assert.That(slice.GetLineIndex()).IsEqualTo(3);
        await Assert.That(slice.Detach().GetLineIndex()).IsEqualTo(0);
    }

    /// <summary>Loops that skip several characters at a time must stop at a break in any position, and only at one.</summary>
    [Test]
    [Arguments('a')]
    [Arguments('\t')]
    [Arguments('\v')]
    [Arguments('\u000E')]
    [Arguments('\u4E2D')]
    [Arguments('\u800A')]
    [Arguments('\u800D')]
    [Arguments('\uFFFF')]
    public async Task OneBreakAtEveryPositionInLongerText(char filler)
    {
        foreach (string lineBreak in new[] { "\n", "\r", "\r\n" })
        {
            for (int at = 0; at <= 26; at++)
            {
                string source = new string(filler, at) + lineBreak + new string(filler, 26);
                for (int start = 0; start <= source.Length; start++)
                {
                    bool after = start >= at + lineBreak.Length;
                    var expected = after ? (1, start - at - lineBreak.Length) : (0, start);
                    var view = new Stringlet(source, start, 0);
                    if (view.GetLinePosition() != expected || view.GetLineIndex() != expected.Item1)
                        throw new InvalidOperationException($"{Slice.Escape(source)} at {start}: {view.GetLinePosition()}, {view.GetLineIndex()}, expected {expected}");
                }
            }
        }
        await Task.CompletedTask;
    }

    // ---- Property: agreement with TextReader.ReadLine ----

    private static readonly Gen<(string Source, int Start)> Inputs_ =
        from source in Gen.String[Gen.Char["ab\r\n"], 0, 80] // both sides of every ShortLine*Prefix (8 to 41)
        from start in Gen.Int[0, source.Length]
        select (source, start);

    /// <summary>
    /// Mixed breaks close together, next to characters that the .NET Framework build, which reads eight at a time, could take for
    /// one: tabs, '\0' and characters with their top bit set. Every start, in strings that end right after it too.
    /// </summary>
    [Test]
    public void EveryStartInMixedBreaksMatchesALoop()
    {
        var random = new Random(11);
        const string alphabet = "\r\n\r\n\t\0\u000B\u000Ea\u800A\u800D\uFFFF\u0D0A";
        for (int round = 0; round < 3000; round++)
        {
            var chars = new char[random.Next(42)];
            int letters = random.Next(3) * 8; // none, some or many characters that are plainly not breaks
            for (int i = 0; i < chars.Length; i++)
            {
                int pick = random.Next(alphabet.Length + letters);
                chars[i] = pick < alphabet.Length ? alphabet[pick] : 'x';
            }
            string text = new(chars);
            int line = 0, lineStart = 0;
            for (int start = 0; start <= text.Length; start++)
            {
                if (start > 0 && (text[start - 1] == '\n' || (text[start - 1] == '\r' && (start == text.Length || text[start] != '\n'))))
                {
                    line++;
                    lineStart = start;
                }
                var view = new Stringlet(text, start, text.Length - start);
                if (view.GetLinePosition() != (line, start - lineStart) || view.GetLineIndex() != line)
                {
                    throw new DiffException($"{Slice.Escape(text)} from {start}: {view.GetLinePosition()} and {view.GetLineIndex()}, not ({line}, {start - lineStart})");
                }
            }
        }
    }

    [Test]
    public void MatchesReadLine() => Inputs_.Sample(c =>
    {
        // ReadLine over the text before the view: every line it returns but the last ended with a break before the view.
        // A view starting at the \n of \r\n splits that break, which ReadLine would see as complete, so exclude the \r.
        string before = c.Source.Substring(0, c.Start);
        bool splitBreak = before.EndsWith("\r", StringComparison.Ordinal) && c.Start < c.Source.Length && c.Source[c.Start] == '\n';
        if (splitBreak) before = before.Substring(0, before.Length - 1);
        var lines = new List<string>();
        using (var reader = new StringReader(before))
            for (string? line; (line = reader.ReadLine()) is not null;) lines.Add(line);
        bool endsWithBreak = before.Length > 0 && (before[before.Length - 1] is '\r' or '\n');
        int expectedLine = endsWithBreak ? lines.Count : Math.Max(lines.Count - 1, 0);
        int expectedColumn = endsWithBreak ? 0 : lines.Count == 0 ? 0 : lines[lines.Count - 1].Length;
        if (splitBreak) expectedColumn++;

        var view = new Stringlet(c.Source, c.Start, 0);
        var actual = view.GetLinePosition();
        if (actual != (expectedLine, expectedColumn))
            throw new InvalidOperationException($"{Slice.Escape(c.Source)} at {c.Start}: {actual}, expected {(expectedLine, expectedColumn)}");
        // GetLineIndex has its own count-only path.
        if (view.GetLineIndex() != expectedLine)
            throw new InvalidOperationException($"{Slice.Escape(c.Source)} at {c.Start}: GetLineIndex {view.GetLineIndex()}, expected {expectedLine}");
    }, iter: 10000);
}
