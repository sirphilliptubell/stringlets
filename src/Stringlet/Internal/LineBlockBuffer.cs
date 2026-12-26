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

    // The current line is kept as numbers over the block, not as a view: storing a view stores a reference, which costs a GC
    // write barrier on every line.
    private string? _block;
    private int _next; // where the next line of the block starts, or -1
    private int _start;
    private int _length;

    public LineBlockBuffer(int blockSize)
    {
        _capacity = blockSize;
        _buffer = null;
        _count = 0;
        _endOfInput = false;
        _block = null;
        _next = -1;
        _start = 0;
        _length = 0;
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
            _next = 0;
        }
        return true;
    }

    /// <summary>Records a read of <paramref name="charsRead"/> characters; 0 marks the end of the input.</summary>
    public void Advance(int charsRead)
    {
        if (charsRead <= 0) _endOfInput = true;
        else _count += charsRead;
    }

    /// <summary>The line that <see cref="TryNextLine"/> moved to.</summary>
    public Stringlet Current => Stringlet.CreateUnchecked(_block, _start, _length);

    /// <summary>Moves to the next line of the current block. When none is left, returns false and forgets the block.</summary>
    public bool TryNextLine()
    {
        int start = _next;
        if (start < 0)
        {
            Clear();
            return false;
        }
        _start = start;
        _length = FindLine(_block!, start, _length, out _next);
        return true;
    }

    /// <summary>Forgets the block, so <see cref="Current"/> is the default view.</summary>
    public void Clear()
    {
        _block = null;
        _next = -1;
        _start = _length = 0;
    }

    /// <summary>
    /// The length of the line of <paramref name="block"/> at <paramref name="start"/> (which is before its end). Only the final block
    /// can end without a terminator.
    /// <paramref name="next"/> is where the line after it starts, or -1. <paramref name="previous"/> is the length of the line before.
    /// </summary>
    internal static int FindLine(string block, int start, int previous, out int next)
    {
#if NETCOREAPP3_0_OR_GREATER
        int length = block.AsSpan(start).IndexOfAny('\r', '\n');
        if (length < 0)
        {
            next = -1;
            return block.Length - start;
        }
        int index = start + length;
#else
        // A span costs more here than reading the characters of a short line one by one, and lines tend to be like the one before.
        int index = start, near = previous > ShortLine ? start : block.Length - start > ShortLine ? start + ShortLine : block.Length;
        for (; index < near; index++)
        {
            char c = block[index];
            if (c <= '\r' && (c == '\r' || c == '\n')) break;
        }
        if (index == near && index < block.Length) index = IndexOfTerminator(block, index);
        int length = index - start;
        if (index == block.Length)
        {
            next = -1;
            return length;
        }
#endif
        // A block never ends between CR and LF (see Publish), so the LF of a CRLF is always in this block.
        int after = index + 1;
        if (block[index] == '\r' && after < block.Length && block[after] == '\n') after++;
        next = after < block.Length ? after : -1;
        return length;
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
        _next = 0;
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
        _next = -1; // Current stays the last line
        if (buffer is not null) ArrayPool<char>.Shared.Return(buffer);
    }
}
