#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Stringlets;

public readonly partial struct Stringlet
{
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
}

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
                if (blocks.TryNextLine(ref _current)) return new ValueTask<bool>(true);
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
            if (_blocks.TryNextLine(ref _current)) return true;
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
