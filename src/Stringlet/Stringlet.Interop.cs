using System;
using System.Collections;
using System.Collections.Generic;
#if NET6_0_OR_GREATER
using System.Text;
using System.Text.Json.Serialization;
#endif

namespace Stringlets;

#if NET6_0_OR_GREATER
[JsonConverter(typeof(StringletJsonConverter))]
public readonly partial struct Stringlet : ISpanFormattable
#else
public readonly partial struct Stringlet : IFormattable
#endif
{
    /// <summary>Returns the characters of the view; <paramref name="format"/> is ignored, as it is for strings.</summary>
    string IFormattable.ToString(string? format, IFormatProvider? formatProvider) => ToString();

#if NET6_0_OR_GREATER
    /// <summary>Copies the characters of the view into <paramref name="destination"/>; <paramref name="format"/> is ignored.</summary>
    bool ISpanFormattable.TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        if (AsSpan().TryCopyTo(destination))
        {
            charsWritten = _length;
            return true;
        }
        charsWritten = 0;
        return false;
    }

    /// <summary>Returns an enumeration of the <see cref="Rune"/> values in this view, like <see cref="string.EnumerateRunes"/>.</summary>
    public RuneEnumerator EnumerateRunes() => new(this);
#endif
}

#if NET6_0_OR_GREATER
/// <summary>Enumerates the <see cref="Rune"/> values of a <see cref="Stringlet"/>. Invalid UTF-16 sequences yield <see cref="Rune.ReplacementChar"/>.</summary>
public struct RuneEnumerator : IEnumerable<Rune>, IEnumerator<Rune>
{
    // The view's string and bounds, read directly on each step (change perf-parity-round-1).
    private readonly string? _value;
    private readonly int _start;
    private readonly int _end;
    private int _nextIndex;
    private Rune _current;

    internal RuneEnumerator(Stringlet source)
    {
        _value = source.OriginalString;
        _start = source.Start;
        _end = _start + source.Length;
        _nextIndex = _start;
        _current = default;
    }

    /// <summary>Gets the current rune.</summary>
    public readonly Rune Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Returns this enumerator.</summary>
    public readonly RuneEnumerator GetEnumerator() => this;

    IEnumerator<Rune> IEnumerable<Rune>.GetEnumerator() => this;

    IEnumerator IEnumerable.GetEnumerator() => this;

    /// <summary>Advances to the next rune.</summary>
    public bool MoveNext()
    {
        int i = _nextIndex;
        if (i >= _end)
        {
            _current = default;
            return false;
        }
        char c = _value![i];
        if (!char.IsSurrogate(c))
        {
            _current = new Rune(c);
            _nextIndex = i + 1;
            return true;
        }
        Rune.DecodeFromUtf16(_value.AsSpan(i, _end - i), out _current, out int charsConsumed);
        _nextIndex = i + charsConsumed;
        return true;
    }

    /// <summary>Resets to before the first rune.</summary>
    public void Reset()
    {
        _nextIndex = _start;
        _current = default;
    }

    /// <inheritdoc />
    public readonly void Dispose()
    {
    }
}
#endif
