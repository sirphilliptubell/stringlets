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

    private Stringlet _remaining;
    private Stringlet _current;
    private bool _active;

    internal LineEnumerator(Stringlet source)
    {
        _remaining = source;
        _current = default;
        _active = true;
    }

    /// <summary>Gets the current line, without its terminator.</summary>
    public readonly Stringlet Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Advances to the next line.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool MoveNext()
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return MoveNextFramework();
#else
        if (!_active)
        {
            _current = default;
            return false;
        }

        ReadOnlySpan<char> remaining = _remaining.AsSpan();
#if NET8_0_OR_GREATER
        int idx = remaining.IndexOfAny(s_newLineChars);
#elif NET6_0_OR_GREATER
        int idx = remaining.IndexOfAny(NewLineChars.AsSpan());
#else
        int idx;
        if (!DictionaryHashing.RuntimeHashes)
        {
            // .NET Framework: string's own search over the remaining range (change perf-parity-round-1).
            idx = remaining.Length == 0 ? -1 : _remaining.OriginalString!.IndexOfAny(s_newLineArray, _remaining.Start, remaining.Length);
            if (idx >= 0) idx -= _remaining.Start;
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
            _current = _remaining.SliceUnchecked(0, idx);
            _remaining = _remaining.SliceUnchecked(idx + stride);
        }
        else
        {
            _current = _remaining;
            _remaining = default;
            _active = false;
        }
        return true;
#endif
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <inheritdoc />
    public readonly void Dispose()
    {
    }
}
