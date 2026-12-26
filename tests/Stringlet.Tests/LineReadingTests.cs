using System.Collections.Generic;
using System.IO;
using System.Text;
#if NET6_0_OR_GREATER && !STRINGLET_NETSTANDARD
using System.Threading;
#endif

namespace Stringlets.Tests;

/// <summary>Reading lines from readers and files (spec: line-reading). The oracle is a <see cref="TextReader.ReadLine"/> loop.</summary>
public class LineReadingTests
{
    // ---- Helpers ----

    private static List<string> ReadLineOracle(string text)
    {
        var lines = new List<string>();
        var reader = new StringReader(text);
        while (reader.ReadLine() is { } line) lines.Add(line);
        return lines;
    }

    private static List<string> Read(TextReader reader, int blockSize = 0)
    {
        IEnumerable<Stringlet> lines = blockSize == 0 ? Stringlet.ReadLines(reader) : Stringlet.ReadLines(reader, blockSize);
        var result = new List<string>();
        foreach (Stringlet line in lines)
        {
            if (line.IsNull) throw new InvalidOperationException("null-state line");
            result.Add(line.ToString());
        }
        return result;
    }

    private static List<string> Read(string text, int blockSize = 0) => Read(new StringReader(text), blockSize);

    private static string Show(List<string> lines) => "[" + string.Join(", ", lines.Select(Slice.Escape)) + "]";

    private static void AssertSame(List<string> expected, List<string> actual, string context)
    {
        if (!expected.SequenceEqual(actual)) throw new InvalidOperationException($"{context}: expected {Show(expected)}, got {Show(actual)}");
    }

    /// <summary>A reader whose reads return at most one character.</summary>
    private sealed class OneCharReader : TextReader
    {
        private readonly string _text;
        private int _position;

        public OneCharReader(string text) => _text = text;

        public override int Peek() => _position < _text.Length ? _text[_position] : -1;

        public override int Read() => _position < _text.Length ? _text[_position++] : -1;

        public override int Read(char[] buffer, int index, int count)
        {
            if (count == 0 || _position >= _text.Length) return 0;
            buffer[index] = _text[_position++];
            return 1;
        }

#if NET6_0_OR_GREATER && !STRINGLET_NETSTANDARD
        public override async ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            if (buffer.Length == 0 || _position >= _text.Length) return 0;
            buffer.Span[0] = _text[_position++];
            return 1;
        }
#endif
    }

    /// <summary>A string reader that records whether it was disposed.</summary>
    private sealed class TrackingReader : StringReader
    {
        public TrackingReader(string text) : base(text)
        {
        }

        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task EmptyInputYieldsNoLines() => await Assert.That(Read("").Count).IsEqualTo(0);

    [Test]
    public async Task TrailingTerminatorAddsNoLine() => await Assert.That(Read("a\nb\n")).IsEquivalentTo(new[] { "a", "b" });

    [Test]
    public async Task TerminatorsOnly() => await Assert.That(Read("\r\n\n\r")).IsEquivalentTo(new[] { "", "", "" });

    [Test]
    public async Task CrLfSplitAcrossBlocks() => await Assert.That(Read("ab\r\ncd", 3)).IsEquivalentTo(new[] { "ab", "cd" });

    [Test]
    public async Task OtherUnicodeBreaksDoNotEndALine() =>
        await Assert.That(Read("a\u2028b\u0085c\fd")).IsEquivalentTo(new[] { "a\u2028b\u0085c\fd" });

    [Test]
    public async Task LongLineIsYieldedWhole()
    {
        string longLine = new('x', 10_000);
        List<string> lines = Read(longLine + "\nx", 16);
        await Assert.That(lines.Count).IsEqualTo(2);
        await Assert.That(lines[0]).IsEqualTo(longLine);
        await Assert.That(lines[1]).IsEqualTo("x");
    }

    [Test]
    public async Task InvalidBlockSizeThrowsAtTheCall()
    {
        var reader = new StringReader("a");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => Stringlet.ReadLines(reader, 0)).ParamName).IsEqualTo("blockSize");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => Stringlet.ReadLines(reader, -1)).ParamName).IsEqualTo("blockSize");
    }

    [Test]
    public async Task NullReaderThrowsAtTheCall()
    {
        await Assert.That(Assert.Throws<ArgumentNullException>(() => Stringlet.ReadLines((TextReader)null!)).ParamName).IsEqualTo("reader");
        await Assert.That(Assert.Throws<ArgumentNullException>(() => Stringlet.ReadLines((TextReader)null!, 8)).ParamName).IsEqualTo("reader");
    }

    [Test]
    public async Task ReaderIsLeftOpen()
    {
        var reader = new TrackingReader("a\nb");
        IEnumerable<Stringlet> lines = Stringlet.ReadLines(reader);
        using (IEnumerator<Stringlet> e = lines.GetEnumerator())
        {
            while (e.MoveNext())
            {
            }
        }
        await Assert.That(reader.Disposed).IsFalse();
        await Assert.That(reader.Read()).IsEqualTo(-1);
    }

    [Test]
    public async Task CurrentIsNullStateOutsideTheLinesAndStaysAfterDispose()
    {
        // From a StringReader, and from another reader in one block and in several.
        foreach (Func<IEnumerable<Stringlet>> lines in new Func<IEnumerable<Stringlet>>[]
        {
            () => Stringlet.ReadLines(new StringReader("ab\ncd")),
            () => Stringlet.ReadLines(new OneCharReader("ab\ncd")),
            () => Stringlet.ReadLines(new OneCharReader("ab\ncd"), 3),
        })
        {
            IEnumerator<Stringlet> e = lines().GetEnumerator();
            await Assert.That(e.Current.IsNull).IsTrue();
            await Assert.That(e.MoveNext()).IsTrue();
            await Assert.That(e.Current.ToString()).IsEqualTo("ab");
            await Assert.That(e.MoveNext()).IsTrue();
            await Assert.That(e.Current.ToString()).IsEqualTo("cd");
            for (int i = 0; i < 2; i++)
            {
                await Assert.That(e.MoveNext()).IsFalse();
                await Assert.That(e.Current.IsNull).IsTrue();
            }

            e = lines().GetEnumerator();
            e.MoveNext();
            e.Dispose();
            await Assert.That(e.Current.ToString()).IsEqualTo("ab");
            await Assert.That(e.MoveNext()).IsFalse();
            await Assert.That(e.Current.IsNull).IsTrue();
        }
    }

    [Test]
    public async Task SecondEnumerationThrows()
    {
        IEnumerable<Stringlet> lines = Stringlet.ReadLines(new StringReader("a"));
        using IEnumerator<Stringlet> first = lines.GetEnumerator();
        Assert.Throws<InvalidOperationException>(() => lines.GetEnumerator());
        await Assert.That(first.MoveNext()).IsTrue();
    }

    [Test]
    public async Task StoppingEarlyLeavesTheReaderAfterTheLastBlock()
    {
        var reader = new TrackingReader("ab\ncd\nef");
        foreach (Stringlet line in Stringlet.ReadLines(reader, 4))
        {
            await Assert.That(line.ToString()).IsEqualTo("ab");
            break;
        }
        // The first block filled the 4-character buffer with "ab\nc"; the rest is still in the reader.
        await Assert.That(reader.Disposed).IsFalse();
        await Assert.That(reader.ReadToEnd()).IsEqualTo("d\nef");
    }

    [Test]
    public async Task LinesFromOneBlockShareAString()
    {
        var text = new StringBuilder();
        for (int i = 0; i < 100; i++) text.Append("line ").Append(i % 10).Append("abc\n");
        string? source = null;
        int count = 0;
        foreach (Stringlet line in Stringlet.ReadLines(new StringReader(text.ToString())))
        {
            source ??= line.OriginalString;
            await Assert.That(ReferenceEquals(line.OriginalString, source)).IsTrue();
            count++;
        }
        await Assert.That(count).IsEqualTo(100);
    }

    [Test]
    public async Task DefaultBlocksStayOffTheLargeObjectHeap()
    {
        string row = new string('r', 79) + "\n";
        var text = new StringBuilder(1_000_000 + row.Length);
        while (text.Length < 1_000_000) text.Append(row);
        int lines = 0, longest = 0;
        // Not a plain StringReader: that one is read without copying, as one block (see the next test).
        foreach (Stringlet line in Stringlet.ReadLines(new TrackingReader(text.ToString())))
        {
            longest = Math.Max(longest, line.OriginalString!.Length);
            lines++;
        }
        await Assert.That(lines).IsEqualTo(text.Length / row.Length);
        await Assert.That(longest).IsLessThan(42_500);
    }

    [Test]
    public async Task AStringReaderIsReadWithoutCopying()
    {
        string text = "first\r\nsecond\nthird";
        var reader = new StringReader(text);
        var lines = new List<string>();
        foreach (Stringlet line in Stringlet.ReadLines(reader))
        {
            await Assert.That(ReferenceEquals(line.OriginalString, text)).IsTrue();
            lines.Add(line.ToString());
        }
        await Assert.That(lines).IsEquivalentTo(new[] { "first", "second", "third" });
        await Assert.That(reader.Peek()).IsEqualTo(-1);
        await Assert.That(Read(new StringReader(""))).IsEmpty();

        // A reader already partly read yields only the rest, as a copy.
        var partly = new StringReader("skip\nkeep\nthis");
        partly.ReadLine();
        await Assert.That(Read(partly)).IsEquivalentTo(new[] { "keep", "this" });
    }

    // ---- Properties ----

    private const string Alphabet = "ab \r\n\f\u0085\u2028\u2029é\ud83d\ude00";

    private static readonly Gen<(string Text, int BlockSize)> Inputs =
        Gen.Select(Gen.String[Gen.Char[Alphabet], 0, 200], Gen.Int[0, 64]);

    /// <summary>A line is searched one way or another by its length and that of the line before.</summary>
    [Test]
    public void LinesOfEveryLengthAfterEveryOtherMatchReadLine()
    {
        foreach (string terminator in new[] { "\n", "\r", "\r\n" })
        {
            for (int first = 0; first <= 45; first++)
            {
                for (int second = 0; second <= 45; second++)
                {
                    // Below CR, but no terminators.
                    string text = new string('\t', first) + terminator + new string('\v', second) + terminator + new string('x', first);
                    foreach (string whole in new[] { text, text + terminator }) AssertSame(ReadLineOracle(whole), Read(whole), $"{first}, {second}, {Slice.Escape(terminator)}");
                }
            }
        }
    }

    [Test]
    public void LinesMatchReadLine() =>
        Inputs.Sample(c => AssertSame(ReadLineOracle(c.Text), Read(c.Text, c.BlockSize), $"{Slice.Escape(c.Text)}, block {c.BlockSize}"));

    [Test]
    public void OneCharacterPerReadMatchesReadLine() =>
        Inputs.Sample(c => AssertSame(ReadLineOracle(c.Text), Read(new OneCharReader(c.Text), c.BlockSize), $"{Slice.Escape(c.Text)}, block {c.BlockSize}"));

    // ---- Files ----

    private static string WriteTemp(string text, Encoding encoding)
    {
        string path = Path.Combine(Path.GetTempPath(), "stringlet-lines-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, text, encoding);
        return path;
    }

    private const string FileText = "first line\r\nsecond é line\n\nfourth \ud83d\ude00\rlast";

    [Test]
    [Arguments("utf8-bom")]
    [Arguments("utf16-bom")]
    [Arguments("utf8-no-bom")]
    public async Task FileLinesMatchFileReadLines(string kind)
    {
        Encoding encoding = kind switch
        {
            "utf8-bom" => new UTF8Encoding(true),
            "utf16-bom" => new UnicodeEncoding(false, true),
            _ => new UTF8Encoding(false),
        };
        string path = WriteTemp(FileText, encoding);
        try
        {
            List<string> expected = File.ReadLines(path).ToList();
            List<string> actual = Stringlet.ReadLines(path).Select(l => l.ToString()).ToList();
            AssertSame(expected, actual, kind);
            await Assert.That(actual.Count).IsEqualTo(5);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task ExplicitEncoding()
    {
        Encoding latin1 = Encoding.GetEncoding(28591);
        string path = WriteTemp("caf\u00e9\n\u00ff\u00e0", latin1);
        try
        {
            List<string> expected = File.ReadLines(path, latin1).ToList();
            List<string> actual = Stringlet.ReadLines(path, latin1).Select(l => l.ToString()).ToList();
            AssertSame(expected, actual, "latin1");
            await Assert.That(actual[0]).IsEqualTo("caf\u00e9");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FileIsClosedAfterAnEarlyExit()
    {
        string path = WriteTemp("a\nb\nc", new UTF8Encoding(false));
        try
        {
            foreach (Stringlet line in Stringlet.ReadLines(path))
            {
                await Assert.That(line.ToString()).IsEqualTo("a");
                break;
            }
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                await Assert.That(stream.CanWrite).IsTrue();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FileCanBeEnumeratedTwice()
    {
        string path = WriteTemp("a\nb\nc", new UTF8Encoding(false));
        try
        {
            IEnumerable<Stringlet> lines = Stringlet.ReadLines(path);
            await Assert.That(lines.Count()).IsEqualTo(3);
            await Assert.That(lines.Count()).IsEqualTo(3);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task InvalidPathMatchesFileReadLines()
    {
        foreach (string? path in new[] { null, "" })
        {
            Exception expected = Catch(() => File.ReadLines(path!));
            Exception actual = Catch(() => Stringlet.ReadLines(path!));
            await Assert.That(actual.GetType()).IsEqualTo(expected.GetType());
            await Assert.That(((ArgumentException)actual).ParamName).IsEqualTo(((ArgumentException)expected).ParamName);
        }

        await Assert.That(Assert.Throws<ArgumentNullException>(() => Stringlet.ReadLines("x", null!)).ParamName).IsEqualTo("encoding");
    }

    private static Exception Catch(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            return e;
        }
        throw new InvalidOperationException("no exception");
    }

#if STRINGLET_NETSTANDARD
    // ---- netstandard2.0 has no async members ----

    [Test]
    public async Task NoAsyncMembersOnNetStandard() =>
        await Assert.That(typeof(Stringlet).GetMethods().Any(m => m.Name == "ReadLinesAsync")).IsFalse();
#endif

#if NET6_0_OR_GREATER && !STRINGLET_NETSTANDARD
    // ---- Async ----

    private static async Task<List<string>> ReadAsync(IAsyncEnumerable<Stringlet> lines)
    {
        var result = new List<string>();
        await foreach (Stringlet line in lines) result.Add(line.ToString());
        return result;
    }

    [Test]
    public async Task AsyncMatchesSync()
    {
        // CsCheck's Sample is synchronous, so the async enumeration is awaited inside it.
        Inputs.Sample(c =>
        {
            IAsyncEnumerable<Stringlet> lines = c.BlockSize == 0
                ? Stringlet.ReadLinesAsync(new OneCharReader(c.Text))
                : Stringlet.ReadLinesAsync(new OneCharReader(c.Text), c.BlockSize);
            AssertSame(Read(c.Text, c.BlockSize), ReadAsync(lines).GetAwaiter().GetResult(), $"{Slice.Escape(c.Text)}, block {c.BlockSize}");
        }, iter: 300);
        await Assert.That(await ReadAsync(Stringlet.ReadLinesAsync(new StringReader("a\r\nb")))).IsEquivalentTo(new[] { "a", "b" });
    }

    [Test]
    public async Task AsyncMethodTokenCancels()
    {
        using var cts = new CancellationTokenSource();
        await using IAsyncEnumerator<Stringlet> e = Stringlet.ReadLinesAsync(new OneCharReader("ab\ncd\nef"), 4, cts.Token).GetAsyncEnumerator();
        await Assert.That(await e.MoveNextAsync()).IsTrue();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await e.MoveNextAsync());
    }

    /// <summary>A reader whose async reads wait until the test releases them.</summary>
    private sealed class GatedReader : TextReader
    {
        private readonly string _text;
        private int _position;
        public readonly TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public GatedReader(string text) => _text = text;

        public override async ValueTask<int> ReadAsync(Memory<char> buffer, CancellationToken cancellationToken = default)
        {
            await Gate.Task.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            int n = Math.Min(buffer.Length, _text.Length - _position);
            _text.AsSpan(_position, n).CopyTo(buffer.Span);
            _position += n;
            return n;
        }
    }

    [Test]
    public async Task APendingReadHonorsATokenCanceledMeanwhile()
    {
        using var cts = new CancellationTokenSource();
        var reader = new GatedReader("ab\ncd");
        IAsyncEnumerator<Stringlet> e = Stringlet.ReadLinesAsync(reader, cts.Token).GetAsyncEnumerator();
        ValueTask<bool> pending = e.MoveNextAsync();
        await Assert.That(pending.IsCompleted).IsFalse();
        cts.Cancel();
        reader.Gate.SetResult();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await pending);
        await e.DisposeAsync();
        await e.DisposeAsync();
        await Assert.That(await e.MoveNextAsync()).IsFalse();
    }

    [Test]
    public async Task DisposingAfterAnEarlyExitIsClean()
    {
        var reader = new GatedReader("ab\ncd\nef");
        reader.Gate.SetResult();
        IAsyncEnumerator<Stringlet> e = Stringlet.ReadLinesAsync(reader, 4).GetAsyncEnumerator();
        await Assert.That(await e.MoveNextAsync()).IsTrue();
        await Assert.That(e.Current.ToString()).IsEqualTo("ab");
        await e.DisposeAsync();
        await Assert.That(await e.MoveNextAsync()).IsFalse();
        await e.DisposeAsync();
    }

    [Test]
    public async Task AsyncEnumeratorTokenCancels()
    {
        using var cts = new CancellationTokenSource();
        await using IAsyncEnumerator<Stringlet> e = Stringlet.ReadLinesAsync(new OneCharReader("ab\ncd\nef"), 4).GetAsyncEnumerator(cts.Token);
        await Assert.That(await e.MoveNextAsync()).IsTrue();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await e.MoveNextAsync());
    }

    [Test]
    public async Task AsyncReaderRulesMatchSync()
    {
        await Assert.That(Assert.Throws<ArgumentNullException>(() => Stringlet.ReadLinesAsync((TextReader)null!)).ParamName).IsEqualTo("reader");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => Stringlet.ReadLinesAsync(new StringReader(""), 0)).ParamName).IsEqualTo("blockSize");

        var reader = new TrackingReader("a\nb");
        IAsyncEnumerable<Stringlet> lines = Stringlet.ReadLinesAsync(reader);
        await Assert.That(await ReadAsync(lines)).IsEquivalentTo(new[] { "a", "b" });
        await Assert.That(reader.Disposed).IsFalse();
        Assert.Throws<InvalidOperationException>(() => lines.GetAsyncEnumerator());
    }

    [Test]
    public async Task AsyncFileRulesMatchSync()
    {
        await Assert.That(Assert.Throws<ArgumentNullException>(() => Stringlet.ReadLinesAsync((string)null!)).ParamName).IsEqualTo("path");
        await Assert.That(Assert.Throws<ArgumentException>(() => Stringlet.ReadLinesAsync("")).ParamName).IsEqualTo("path");

        string path = WriteTemp(FileText, new UTF8Encoding(true));
        try
        {
            IAsyncEnumerable<Stringlet> lines = Stringlet.ReadLinesAsync(path);
            List<string> expected = File.ReadLines(path).ToList();
            AssertSame(expected, await ReadAsync(lines), "first");
            AssertSame(expected, await ReadAsync(lines), "second");

            await foreach (Stringlet line in Stringlet.ReadLinesAsync(path, Encoding.UTF8))
            {
                await Assert.That(line.ToString()).IsEqualTo("first line");
                break;
            }
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
            await Assert.That(stream.CanWrite).IsTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }
#endif
}
