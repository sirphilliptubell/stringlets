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
        return new ReaderLineSequence(reader, blockSize);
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
        return new AsyncReaderLineSequence(reader, blockSize, cancellationToken);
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
        await foreach (Stringlet line in ReadLinesCoreAsync(reader, DefaultReadLinesBlockSize, cancellationToken).ConfigureAwait(false))
        {
            yield return line;
        }
    }

    internal static async IAsyncEnumerable<Stringlet> ReadLinesCoreAsync(TextReader reader, int blockSize, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var blocks = new LineBlockBuffer(blockSize);
        while (true)
        {
            while (blocks.TryNextLine(out Stringlet line)) yield return line;
            if (blocks.Finished) yield break;
            while (blocks.NeedsData)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int read = await reader.ReadAsync(blocks.Buffer.AsMemory(blocks.Count, blocks.Free), cancellationToken).ConfigureAwait(false);
                blocks.Advance(read);
            }
            blocks.Publish();
        }
    }

    #endregion
#endif
}

/// <summary>The lines of a caller-owned reader; enumerable once (spec: line-reading).</summary>
internal sealed class ReaderLineSequence : IEnumerable<Stringlet>
{
    private TextReader? _reader;
    private readonly int _blockSize;

    public ReaderLineSequence(TextReader reader, int blockSize)
    {
        _reader = reader;
        _blockSize = blockSize;
    }

    public IEnumerator<Stringlet> GetEnumerator()
    {
        TextReader? reader = _reader;
        _reader = null;
        if (reader is null) throw new InvalidOperationException("The lines of a TextReader can be enumerated only once.");
        return new LineReaderEnumerator(reader, ownsReader: false, _blockSize);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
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
        new LineReaderEnumerator(Stringlet.OpenReadLinesFile(_path, _encoding, asynchronous: false), ownsReader: true, Stringlet.DefaultReadLinesBlockSize);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal sealed class LineReaderEnumerator : IEnumerator<Stringlet>
{
    private TextReader? _reader;
    private readonly bool _ownsReader;
    private readonly LineBlockBuffer _blocks;
    private Stringlet _current;

    public LineReaderEnumerator(TextReader reader, bool ownsReader, int blockSize)
    {
        _reader = reader;
        _ownsReader = ownsReader;
        _blocks = new LineBlockBuffer(blockSize);
    }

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

        LineBlockBuffer blocks = _blocks;
        while (true)
        {
            if (blocks.TryNextLine(out _current)) return true;
            if (blocks.Finished)
            {
                _current = default;
                return false;
            }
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
/// <summary>The lines of a caller-owned reader, read asynchronously; enumerable once.</summary>
internal sealed class AsyncReaderLineSequence : IAsyncEnumerable<Stringlet>
{
    private TextReader? _reader;
    private readonly int _blockSize;
    private readonly System.Threading.CancellationToken _cancellationToken;

    public AsyncReaderLineSequence(TextReader reader, int blockSize, System.Threading.CancellationToken cancellationToken)
    {
        _reader = reader;
        _blockSize = blockSize;
        _cancellationToken = cancellationToken;
    }

    public IAsyncEnumerator<Stringlet> GetAsyncEnumerator(System.Threading.CancellationToken cancellationToken = default)
    {
        TextReader? reader = _reader;
        _reader = null;
        if (reader is null) throw new InvalidOperationException("The lines of a TextReader can be enumerated only once.");
        // The iterator's [EnumeratorCancellation] parameter receives the method's token; the compiler links it with
        // the token passed here.
        return Stringlet.ReadLinesCoreAsync(reader, _blockSize, _cancellationToken).GetAsyncEnumerator(cancellationToken);
    }
}
#endif
