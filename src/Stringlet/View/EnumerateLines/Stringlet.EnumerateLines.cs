using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// Lazily enumerates the lines of this view without allocating. Lines end at CR, LF, CRLF, NEL, LS, PS or FF,
    /// matching <c>MemoryExtensions.EnumerateLines</c>; text after the last terminator (even if empty) is the final line.
    /// </summary>
    public LineEnumerable EnumerateLines() => new(this);
}

/// <summary>A non-allocating sequence of the lines of a <see cref="Stringlet"/>.</summary>
public readonly struct LineEnumerable : IEnumerable<Stringlet>
{
    private readonly Stringlet _source;

    internal LineEnumerable(Stringlet source) => _source = source;

    /// <summary>Returns the enumerator.</summary>
    public LineEnumerator GetEnumerator() => new(_source);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the lines of a <see cref="Stringlet"/>.</summary>
public partial struct LineEnumerator : IEnumerator<Stringlet>
{
    private const string NewLineChars = "\r\n\f\u0085\u2028\u2029";
#if NET8_0_OR_GREATER
    // Six values: plain IndexOfAny falls back to a slow probabilistic search above five, so use a static SearchValues
    // (as MemoryExtensions.EnumerateLines does).
    private static readonly System.Buffers.SearchValues<char> s_newLineChars = System.Buffers.SearchValues.Create(NewLineChars);
#endif
#if !NET6_0_OR_GREATER
    private static readonly char[] s_newLineArray = NewLineChars.ToCharArray();
#endif

    // The current line and the rest are numbers over one string: a view for each would store two references on every line.
    private string? _text;
    private int _start;
    private int _length;
    private int _next; // where the next line starts
    private readonly int _end;
    private bool _active;

    internal LineEnumerator(Stringlet source)
    {
        _text = source.OriginalString;
        _start = _next = source.Start;
        _length = 0;
        _end = source.Start + source.Length;
        _active = true;
    }

    /// <summary>Gets the current line, without its terminator.</summary>
    public readonly Stringlet Current => Stringlet.CreateUnchecked(_text, _start, _length);

    readonly object IEnumerator.Current => Current;

    /// <summary>Advances to the next line.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool MoveNext()
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return MoveNextFramework();
#else
        if (!_active) return End();

        int start = _next;
        ReadOnlySpan<char> remaining = _text.AsSpan(start, _end - start);
        _start = start;
#if NET8_0_OR_GREATER
        int idx = remaining.IndexOfAny(s_newLineChars);
#elif NET6_0_OR_GREATER
        int idx = remaining.IndexOfAny(NewLineChars.AsSpan());
#else
        int idx;
        if (!DictionaryHashing.RuntimeHashes)
        {
            // .NET Framework: string's own search over the remaining range (change perf-parity-round-1).
            idx = remaining.Length == 0 ? -1 : _text!.IndexOfAny(s_newLineArray, start, remaining.Length);
            if (idx >= 0) idx -= start;
        }
        else
        {
            idx = remaining.IndexOfAny(NewLineChars.AsSpan());
        }
#endif
        if ((uint)idx < (uint)remaining.Length)
        {
            int stride = 1;
            if (remaining[idx] == '\r' && (uint)(idx + 1) < (uint)remaining.Length && remaining[idx + 1] == '\n')
            {
                stride = 2;
            }
            _length = idx;
            _next = start + idx + stride;
        }
        else
        {
            _length = remaining.Length;
            _active = false;
        }
        return true;
#endif
    }

    private bool End()
    {
        _text = null;
        _start = _length = 0;
        return false;
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <inheritdoc />
    public readonly void Dispose()
    {
    }
}
