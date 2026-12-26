using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// The block size of the overloads without one: 32,768 characters, so each block string (about 64 KB) stays off the
    /// large object heap (spec: line-reading, design D2).
    /// </summary>
    internal const int DefaultReadLinesBlockSize = 32_768;

    /// <summary>
    /// Reads the lines of <paramref name="reader"/> as views over shared block strings, instead of one new string per line.
    /// </summary>
    /// <remarks>
    /// <para>Yields exactly the lines a loop calling <see cref="TextReader.ReadLine"/> returns: lines end at CR, LF or CRLF,
    /// and a terminator at the end of the text doesn't add an empty line. Unlike <see cref="EnumerateLines"/>, NEL, LS, PS
    /// and FF don't end a line.</para>
    /// <para>Text is read in blocks of about 32,768 characters, and the lines of a block are views over one string. A line
    /// you keep holds its whole block alive; use <see cref="Detach()"/> or a <see cref="StringletPool"/> for lines you
    /// store.</para>
    /// <para>The sequence can be enumerated once. The reader is not disposed.</para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <example>
    /// <code>
    /// using var reader = new StringReader("one\ntwo\r\nthree");
    /// Console.WriteLine(string.Join(",", Stringlet.ReadLines(reader))); // one,two,three
    /// </code>
    /// </example>
    public static IEnumerable<Stringlet> ReadLines(TextReader reader) => ReadLines(reader, DefaultReadLinesBlockSize);

    /// <summary>
    /// Reads the lines of <paramref name="reader"/> as views over shared block strings of about <paramref name="blockSize"/>
    /// characters. Smaller blocks keep less text alive per kept line; larger blocks make fewer strings.
    /// </summary>
    /// <remarks>See <see cref="ReadLines(TextReader)"/>. A line longer than the block is still yielded whole.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blockSize"/> is zero or negative.</exception>
    public static IEnumerable<Stringlet> ReadLines(TextReader reader, int blockSize)
    {
        if (reader is null) ThrowHelper.ThrowArgumentNull(nameof(reader));
        if (blockSize <= 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(blockSize));
        // A StringReader's text is taken whole as the only block, so it needs none of the block logic.
        if (reader.GetType() == typeof(StringReader)) return new StringReaderLines(reader);
        return new LineReader(reader, ownsReader: false, blockSize);
    }

    /// <summary>
    /// Reads the lines of a UTF-8 file (or another encoding detected from its byte order mark) as views over shared block
    /// strings, like <see cref="File.ReadLines(string)"/>.
    /// </summary>
    /// <remarks>
    /// The file is opened when enumeration starts and closed when it ends or the enumerator is disposed; each enumeration
    /// reads the file again. Line rules and retention are as described for <see cref="ReadLines(TextReader)"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public static IEnumerable<Stringlet> ReadLines(string path) => ReadLines(path, Encoding.UTF8);

    /// <summary>
    /// Reads the lines of a file in <paramref name="encoding"/> (unless its byte order mark says otherwise) as views over
    /// shared block strings, like <see cref="File.ReadLines(string, Encoding)"/>.
    /// </summary>
    /// <remarks>See <see cref="ReadLines(string)"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="encoding"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public static IEnumerable<Stringlet> ReadLines(string path, Encoding encoding)
    {
        CheckReadLinesPath(path, encoding);
        return new FileLineSequence(path, encoding);
    }

    private static void CheckReadLinesPath(string path, Encoding encoding)
    {
        if (path is null) ThrowHelper.ThrowArgumentNull(nameof(path));
        if (path.Length == 0) ThrowHelper.ThrowArgument("Empty path name is not legal.", nameof(path));
        if (encoding is null) ThrowHelper.ThrowArgumentNull(nameof(encoding));
    }

    internal static StreamReader OpenReadLinesFile(string path, Encoding encoding, bool asynchronous)
    {
        FileOptions options = asynchronous ? FileOptions.Asynchronous | FileOptions.SequentialScan : FileOptions.SequentialScan;
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, options);
        return new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true);
    }
}

/// <summary>The lines of a file, reopened for each enumeration.</summary>
internal sealed class FileLineSequence : IEnumerable<Stringlet>
{
    private readonly string _path;
    private readonly Encoding _encoding;

    public FileLineSequence(string path, Encoding encoding)
    {
        _path = path;
        _encoding = encoding;
    }

    public IEnumerator<Stringlet> GetEnumerator() =>
        new LineReader(Stringlet.OpenReadLinesFile(_path, _encoding, asynchronous: false), ownsReader: true, Stringlet.DefaultReadLinesBlockSize);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// The lines of a <see cref="StringReader"/> (exactly that type), as one object that is both the sequence and its
/// enumerator. The reader's text is taken whole with <c>ReadToEnd</c> on the first <see cref="MoveNext"/>, which returns
/// the string it reads without copying when nothing has been read from it, and the lines are views over it.
/// </summary>
internal sealed class StringReaderLines : IEnumerable<Stringlet>, IEnumerator<Stringlet>
{
    // The current line is kept as numbers over the text, not as a view: storing a view stores a reference, which costs a GC
    // write barrier on every line.
    private TextReader? _reader;
    private string? _text;
    private int _next; // where the next line starts; 0 before the first line, -1 after the last
    private int _start;
    private int _length;
    private bool _enumerated;

    public StringReaderLines(TextReader reader) => _reader = reader;

    public IEnumerator<Stringlet> GetEnumerator()
    {
        if (_enumerated) throw new InvalidOperationException("The lines of a TextReader can be enumerated only once.");
        _enumerated = true;
        return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public Stringlet Current => Stringlet.CreateUnchecked(_text!, _start, _length);

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        int start = _next;
        if (start <= 0 && !TryStart()) return false;
        _start = start;
        _length = LineBlockBuffer.FindLine(_text!, start, _length, out _next);
        return true;
    }

    /// <summary>Takes the reader's text before the first line. Returns false when there is none, or no line is left.</summary>
    private bool TryStart()
    {
        TextReader? reader = _reader;
        _reader = null;
        string? text = _next == 0 ? reader?.ReadToEnd() : null;
        if (text is { Length: 0 }) text = null;
        _text = text;
        if (text is not null) return true;
        _next = -1;
        _start = _length = 0;
        return false;
    }

    public void Reset() => throw new NotSupportedException();

    public void Dispose()
    {
        _reader = null;
        _next = -1; // Current stays the last line
    }
}

/// <summary>
/// The lines of a reader, as one object that is both the sequence and its enumerator (change rewrite-read-lines). For a
/// caller's reader, <see cref="GetEnumerator"/> hands out this object once (spec: line-reading, single enumeration);
/// <see cref="FileLineSequence"/> creates one that owns its file for each enumeration.
/// </summary>
internal sealed class LineReader : IEnumerable<Stringlet>, IEnumerator<Stringlet>
{
    private TextReader? _reader;
    private readonly bool _ownsReader;
    private bool _enumerated;
    private LineBlockBuffer _blocks; // mutable struct: used in place, never copied

    public LineReader(TextReader reader, bool ownsReader, int blockSize)
    {
        _reader = reader;
        _ownsReader = ownsReader;
        _enumerated = ownsReader; // a file's reader is already its enumeration's
        _blocks = new LineBlockBuffer(blockSize);
    }

    public IEnumerator<Stringlet> GetEnumerator()
    {
        if (_enumerated) throw new InvalidOperationException("The lines of a TextReader can be enumerated only once.");
        _enumerated = true;
        return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public Stringlet Current => _blocks.Current;

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        TextReader? reader = _reader;
        if (reader is null)
        {
            _blocks.Clear();
            return false;
        }

        ref LineBlockBuffer blocks = ref _blocks;
        while (true)
        {
            if (blocks.TryNextLine()) return true;
            if (blocks.Finished) return false;
            if (blocks.IsFresh && blocks.TryTakeStringReader(reader)) continue;
            while (blocks.NeedsData) blocks.Advance(reader.Read(blocks.Buffer, blocks.Count, blocks.Free));
            blocks.Publish();
        }
    }

    public void Reset() => throw new NotSupportedException();

    public void Dispose()
    {
        TextReader? reader = _reader;
        _reader = null;
        _blocks.Dispose();
        if (_ownsReader) reader?.Dispose();
    }
}
