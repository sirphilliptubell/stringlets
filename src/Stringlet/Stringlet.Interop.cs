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
    private readonly Stringlet _source;
    private int _nextIndex;
    private Rune _current;

    internal RuneEnumerator(Stringlet source)
    {
        _source = source;
        _nextIndex = 0;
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
        ReadOnlySpan<char> span = _source.AsSpan();
        if ((uint)_nextIndex >= (uint)span.Length)
        {
            _current = default;
            return false;
        }
        Rune.DecodeFromUtf16(span.Slice(_nextIndex), out _current, out int charsConsumed);
        _nextIndex += charsConsumed;
        return true;
    }

    /// <summary>Resets to before the first rune.</summary>
    public void Reset()
    {
        _nextIndex = 0;
        _current = default;
    }

    /// <inheritdoc />
    public readonly void Dispose()
    {
    }
}
#endif
