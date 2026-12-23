using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
#if NET6_0_OR_GREATER
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// The block size of the overloads without one: 32,768 characters, so each block string (about 64 KB) stays off the
    /// large object heap (spec: line-reading, design D2).
    /// </summary>
    internal const int DefaultReadLinesBlockSize = 32_768;

    #region ReadLines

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

    #endregion

#if NET6_0_OR_GREATER
    #region ReadLinesAsync

    /// <summary>
    /// Reads the lines of <paramref name="reader"/> asynchronously as views over shared block strings. See
    /// <see cref="ReadLines(TextReader)"/> for the line rules, retention and single enumeration.
    /// </summary>
    /// <remarks>Cancellation is checked before each read, through <paramref name="cancellationToken"/> and through the token
    /// passed to <c>GetAsyncEnumerator</c>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <example>
    /// <code>
    /// var lines = new List&lt;string&gt;();
    /// await foreach (Stringlet line in Stringlet.ReadLinesAsync(new StringReader("one\ntwo")))
    /// {
    ///     lines.Add(line.ToString());
    /// }
    /// Console.WriteLine(string.Join(",", lines)); // one,two
    /// </code>
    /// </example>
    public static IAsyncEnumerable<Stringlet> ReadLinesAsync(TextReader reader, CancellationToken cancellationToken = default) =>
        ReadLinesAsync(reader, DefaultReadLinesBlockSize, cancellationToken);

    /// <summary>
    /// Reads the lines of <paramref name="reader"/> asynchronously as views over shared block strings of about
    /// <paramref name="blockSize"/> characters. See <see cref="ReadLines(TextReader, int)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blockSize"/> is zero or negative.</exception>
    public static IAsyncEnumerable<Stringlet> ReadLinesAsync(TextReader reader, int blockSize, CancellationToken cancellationToken = default)
    {
        if (reader is null) ThrowHelper.ThrowArgumentNull(nameof(reader));
        if (blockSize <= 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(blockSize));
        return new AsyncLineReader(reader, ownsReader: false, blockSize, cancellationToken);
    }

    /// <summary>
    /// Reads the lines of a UTF-8 file (or another encoding detected from its byte order mark) asynchronously as views over
    /// shared block strings. See <see cref="ReadLines(string)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public static IAsyncEnumerable<Stringlet> ReadLinesAsync(string path, CancellationToken cancellationToken = default) =>
        ReadLinesAsync(path, Encoding.UTF8, cancellationToken);

    /// <summary>
    /// Reads the lines of a file in <paramref name="encoding"/> (unless its byte order mark says otherwise) asynchronously as
    /// views over shared block strings. See <see cref="ReadLines(string, Encoding)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="encoding"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    public static IAsyncEnumerable<Stringlet> ReadLinesAsync(string path, Encoding encoding, CancellationToken cancellationToken = default)
    {
        CheckReadLinesPath(path, encoding);
        return ReadLinesFileAsync(path, encoding, cancellationToken);
    }

    private static async IAsyncEnumerable<Stringlet> ReadLinesFileAsync(string path, Encoding encoding, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using StreamReader reader = OpenReadLinesFile(path, encoding, asynchronous: true);
        await foreach (Stringlet line in ((IAsyncEnumerable<Stringlet>)new AsyncLineReader(reader, ownsReader: false, DefaultReadLinesBlockSize, cancellationToken)).ConfigureAwait(false))
        {
            yield return line;
        }
    }

    #endregion
#endif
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
    private TextReader? _reader;
    private string? _text;
    private int _position;
    private bool _enumerated;
    private Stringlet _current;

    public StringReaderLines(TextReader reader) => _reader = reader;

    public IEnumerator<Stringlet> GetEnumerator()
    {
        if (_enumerated) throw new InvalidOperationException("The lines of a TextReader can be enumerated only once.");
        _enumerated = true;
        return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public Stringlet Current => _current;

    object IEnumerator.Current => _current;

    public bool MoveNext()
    {
        string? text = _text;
        if (text is null)
        {
            TextReader? reader = _reader;
            _reader = null;
            if (reader is null || (text = reader.ReadToEnd()).Length == 0)
            {
                _current = default;
                return false;
            }
            _text = text;
            _position = 0;
        }

        _text = LineBlockBuffer.TakeLine(text, ref _position, out _current);
        return true;
    }

    public void Reset() => throw new NotSupportedException();

    public void Dispose()
    {
        _reader = null;
        _text = null;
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
    private Stringlet _current;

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

    public Stringlet Current => _current;

    object IEnumerator.Current => _current;

    public bool MoveNext()
    {
        TextReader? reader = _reader;
        if (reader is null)
        {
            _current = default;
            return false;
        }

        ref LineBlockBuffer blocks = ref _blocks;
        while (true)
        {
            if (blocks.TryNextLine(out _current)) return true;
            if (blocks.Finished)
            {
                _current = default;
                return false;
            }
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

#if NET6_0_OR_GREATER
/// <summary>
/// The lines of a reader, read asynchronously, as one object that is both the sequence and its enumerator (change
/// rewrite-read-lines). <see cref="MoveNextAsync"/> completes synchronously, without allocating, when the next line is
/// in the current block or the reader's read completes synchronously; only a pending read goes through an async method.
/// </summary>
internal sealed class AsyncLineReader : IAsyncEnumerable<Stringlet>, IAsyncEnumerator<Stringlet>
{
    private TextReader? _reader;
    private readonly bool _ownsReader;
    private bool _enumerated;
    private LineBlockBuffer _blocks; // mutable struct: used in place, never copied
    private Stringlet _current;
    private CancellationToken _cancellationToken;
    private CancellationTokenSource? _linked;

    public AsyncLineReader(TextReader reader, bool ownsReader, int blockSize, CancellationToken cancellationToken)
    {
        _reader = reader;
        _ownsReader = ownsReader;
        _blocks = new LineBlockBuffer(blockSize);
        _cancellationToken = cancellationToken;
    }

    public IAsyncEnumerator<Stringlet> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        if (_enumerated) throw new InvalidOperationException("The lines of a TextReader can be enumerated only once.");
        _enumerated = true;
        // Honor both the method's token and this one (spec: "Asynchronous cancellation"), linking them only when both
        // can be canceled, as the compiler's async iterators do.
        if (cancellationToken.CanBeCanceled)
        {
            if (_cancellationToken.CanBeCanceled)
            {
                _linked = CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken, cancellationToken);
                _cancellationToken = _linked.Token;
            }
            else
            {
                _cancellationToken = cancellationToken;
            }
        }
        return this;
    }

    public Stringlet Current => _current;

    public ValueTask<bool> MoveNextAsync()
    {
        TextReader? reader = _reader;
        if (reader is null)
        {
            _current = default;
            return new ValueTask<bool>(false);
        }

        try
        {
            ref LineBlockBuffer blocks = ref _blocks;
            while (true)
            {
                if (blocks.TryNextLine(out _current)) return new ValueTask<bool>(true);
                if (blocks.Finished)
                {
                    _current = default;
                    return new ValueTask<bool>(false);
                }
                if (blocks.IsFresh && blocks.TryTakeStringReader(reader)) continue;
                while (blocks.NeedsData)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    ValueTask<int> read = reader.ReadAsync(blocks.Buffer.AsMemory(blocks.Count, blocks.Free), _cancellationToken);
                    if (!read.IsCompletedSuccessfully) return MoveNextAfterReadAsync(reader, read);
                    blocks.Advance(read.Result);
                }
                blocks.Publish();
            }
        }
        catch (Exception e)
        {
            // Fail through the returned task, as an async method would.
            return new ValueTask<bool>(Task.FromException<bool>(e));
        }
    }

    /// <summary>The rest of <see cref="MoveNextAsync"/> once a read is pending.</summary>
    private async ValueTask<bool> MoveNextAfterReadAsync(TextReader reader, ValueTask<int> pending)
    {
        _blocks.Advance(await pending.ConfigureAwait(false));
        while (true)
        {
            while (_blocks.NeedsData)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                _blocks.Advance(await reader.ReadAsync(_blocks.Buffer.AsMemory(_blocks.Count, _blocks.Free), _cancellationToken).ConfigureAwait(false));
            }
            _blocks.Publish();
            if (_blocks.TryNextLine(out _current)) return true;
            if (_blocks.Finished)
            {
                _current = default;
                return false;
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        TextReader? reader = _reader;
        _reader = null;
        _blocks.Dispose();
        _linked?.Dispose();
        _linked = null;
        if (_ownsReader) reader?.Dispose();
        return default;
    }
}
#endif
