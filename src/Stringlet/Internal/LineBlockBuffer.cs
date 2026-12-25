using System;
using System.Buffers;

namespace Stringlets;

/// <summary>
/// The block logic behind <c>Stringlet.ReadLines</c> (spec: line-reading, design D1). The caller fills <see cref="Buffer"/>
/// from a reader until <see cref="NeedsData"/> is false, then calls <see cref="Publish"/>, which turns every complete line
/// in the buffer into one string and moves the partial last line to the front. <see cref="TryNextLine"/> then yields the
/// lines of that string as views. Lines end at CR, LF or CRLF, as with <c>TextReader.ReadLine</c>.
/// <para>
/// A mutable struct (change rewrite-read-lines), so a reader holds it inline instead of as an object of its own: keep it
/// in a field or local and call it in place (through <c>ref</c>); a copy would lose its state. The array is rented on
/// first use, so a reader that is never enumerated rents nothing.
/// </para>
/// </summary>
internal struct LineBlockBuffer : IDisposable
{
    private char[]? _buffer;
    private int _capacity;
    private int _count;
    private bool _endOfInput;

    private string? _block;
    private int _position;

    public LineBlockBuffer(int blockSize)
    {
        _capacity = blockSize;
        _buffer = null;
        _count = 0;
        _endOfInput = false;
        _block = null;
        _position = 0;
    }

    /// <summary>The array to read into, at <see cref="Count"/> for up to <see cref="Free"/> characters; rented on first use.</summary>
    public char[] Buffer => _buffer ??= ArrayPool<char>.Shared.Rent(_capacity);

    /// <summary>The number of characters read and not yet published.</summary>
    public int Count => _count;

    /// <summary>The number of characters to read next.</summary>
    public int Free => _capacity - _count;

    /// <summary>Whether the buffer still has room and the reader hasn't reported the end of its input.</summary>
    public bool NeedsData => !_endOfInput && _count < _capacity;

    /// <summary>Whether every line has been yielded.</summary>
    public bool Finished => _endOfInput && _count == 0 && _block is null;

    /// <summary>Whether nothing has been read yet.</summary>
    public bool IsFresh => _buffer is null && !_endOfInput && _count == 0 && _block is null;

    /// <summary>
    /// Reads all of a <see cref="System.IO.StringReader"/> (exactly that type, so no override is skipped) as the only
    /// block, without copying: its <c>ReadToEnd</c> returns the string it reads when nothing has been read from it
    /// (change rewrite-read-lines). Returns false, reading nothing, for any other reader.
    /// </summary>
    public bool TryTakeStringReader(System.IO.TextReader reader)
    {
        if (reader.GetType() != typeof(System.IO.StringReader)) return false;
        string text = reader.ReadToEnd();
        _endOfInput = true;
        if (text.Length != 0)
        {
            _block = text;
            _position = 0;
        }
        return true;
    }

    /// <summary>Records a read of <paramref name="charsRead"/> characters; 0 marks the end of the input.</summary>
    public void Advance(int charsRead)
    {
        if (charsRead <= 0) _endOfInput = true;
        else _count += charsRead;
    }

    /// <summary>Returns the next line of the current block, if any is left.</summary>
    public bool TryNextLine(ref Stringlet line)
    {
        string? block = _block;
        if (block is null)
        {
            line = default;
            return false;
        }

        _block = TakeLine(block, ref _position, ref line);
        return true;
    }

    /// <summary>
    /// Takes the line of <paramref name="block"/> at <paramref name="position"/> (which is before its end) and moves
    /// <paramref name="position"/> past its terminator. <paramref name="line"/> comes in as the line before. Returns <paramref name="block"/>, or null when no line is left.
    /// </summary>
    internal static string? TakeLine(string block, ref int position, ref Stringlet line)
    {
#if NETCOREAPP3_0_OR_GREATER
        int start = position;
        ReadOnlySpan<char> rest = block.AsSpan(start);
        int index = rest.IndexOfAny('\r', '\n');
        if (index < 0)
        {
            // Only the final block can end without a terminator, and it holds at least one character here.
            line = Stringlet.CreateUnchecked(block, start, rest.Length);
            return null;
        }

        line = Stringlet.CreateUnchecked(block, start, index);
        int next = start + index + 1;
        // A block never ends between CR and LF (see Publish), so the LF of a CRLF is always in this block.
        if (rest[index] == '\r' && next < block.Length && block[next] == '\n') next++;
        if (next >= block.Length) return null;
        position = next;
        return block;
#else
        // A span costs more here than reading the characters of a short line one by one.
        int start = position, index = start, near = block.Length - start > ShortLine ? start + ShortLine : block.Length;
        // Lines tend to be like the one before.
        if (line.Length > ShortLine) near = start;
        for (; index < near; index++)
        {
            char c = block[index];
            if (c <= '\r' && (c == '\r' || c == '\n')) break;
        }
        if (index == near && index < block.Length) index = IndexOfTerminator(block, index);
        line = Stringlet.CreateUnchecked(block, start, index - start);
        // Only the final block can end without a terminator, and it holds at least one character here.
        if (index == block.Length) return null;

        int next = index + 1;
        // A block never ends between CR and LF (see Publish), so the LF of a CRLF is always in this block.
        if (block[index] == '\r' && next < block.Length && block[next] == '\n') next++;
        if (next >= block.Length) return null;
        position = next;
        return block;
#endif
    }

#if !NETCOREAPP3_0_OR_GREATER
    private const int ShortLine = 20;

    /// <summary>The position of the first CR or LF from <paramref name="from"/> on, or the end.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int IndexOfTerminator(string block, int from)
    {
        int index = block.AsSpan(from).IndexOfAny('\r', '\n');
        return index < 0 ? block.Length : from + index;
    }
#endif

    /// <summary>
    /// Makes the complete lines read so far into the current block, once <see cref="NeedsData"/> is false and the previous
    /// block has been read. If the full buffer holds no complete line, doubles the buffer instead, so the caller reads more.
    /// </summary>
    public void Publish()
    {
        char[] buffer = Buffer;
        if (_count == 0) return; // End of input with nothing pending: Finished is now true.

        int blockLength;
        if (_endOfInput)
        {
            blockLength = _count;
        }
        else
        {
            ReadOnlySpan<char> filled = buffer.AsSpan(0, _count);
            int last = filled.LastIndexOfAny('\r', '\n');
            // A CR in the last position may be the first half of a CRLF; hold it back until the next read shows.
            if (last == _count - 1 && filled[last] == '\r') last = filled.Slice(0, last).LastIndexOfAny('\r', '\n');
            if (last < 0)
            {
                Grow();
                return;
            }
            blockLength = last + 1;
        }

        _block = new string(buffer, 0, blockLength);
        _position = 0;
        _count -= blockLength;
        if (_count > 0) Array.Copy(buffer, blockLength, buffer, 0, _count);
    }

    private void Grow()
    {
        char[] old = Buffer;
        int capacity = _capacity > int.MaxValue / 2 ? int.MaxValue : _capacity * 2;
        if (capacity == _capacity) ThrowHelper.ThrowOutOfMemory();
        char[] larger = ArrayPool<char>.Shared.Rent(capacity);
        Array.Copy(old, larger, _count);
        _buffer = larger;
        _capacity = capacity;
        ArrayPool<char>.Shared.Return(old);
    }

    /// <summary>Returns the buffer to the pool. Lines already yielded stay valid: they are views over their own strings.</summary>
    public void Dispose()
    {
        char[]? buffer = _buffer;
        _buffer = null;
        _block = null;
        if (buffer is not null) ArrayPool<char>.Shared.Return(buffer);
    }
}
