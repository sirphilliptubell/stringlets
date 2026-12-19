#if NET6_0_OR_GREATER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace Stringlets;

public sealed partial class StringletBuilder
{
    /// <summary>Appends <paramref name="value"/>'s UTF-16 characters.</summary>
    public StringletBuilder Append(Rune value)
    {
        Span<char> chars = stackalloc char[2];
        AppendCopy(chars.Slice(0, value.EncodeToUtf16(chars)));
        return this;
    }

    /// <summary>Inserts <paramref name="value"/>'s UTF-16 characters at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, Rune value)
    {
        CheckInsertIndex(index);
        Span<char> chars = stackalloc char[2];
        return InsertSpan(index, chars.Slice(0, value.EncodeToUtf16(chars)));
    }

    /// <summary>Replaces every <paramref name="oldRune"/> with <paramref name="newRune"/>.</summary>
    public StringletBuilder Replace(Rune oldRune, Rune newRune) => Replace(oldRune, newRune, 0, _length);

    /// <summary>Replaces every <paramref name="oldRune"/> with <paramref name="newRune"/> within a range.</summary>
    public StringletBuilder Replace(Rune oldRune, Rune newRune, int startIndex, int count)
    {
        if (oldRune.IsBmp && newRune.IsBmp) return Replace((char)oldRune.Value, (char)newRune.Value, startIndex, count);
        Span<char> oldChars = stackalloc char[2];
        Span<char> newChars = stackalloc char[2];
        return Replace(oldChars.Slice(0, oldRune.EncodeToUtf16(oldChars)), newChars.Slice(0, newRune.EncodeToUtf16(newChars)), startIndex, count);
    }

    /// <summary>Gets the <see cref="Rune"/> that begins at <paramref name="index"/>.</summary>
    /// <exception cref="ArgumentException">The characters at <paramref name="index"/> are not a valid scalar value.</exception>
    public Rune GetRuneAt(int index)
    {
        if (!TryGetRuneAt(index, out Rune value)) ThrowHelper.ThrowArgument("Cannot extract a Unicode scalar value from the specified index in the input.", nameof(index));
        return value;
    }

    /// <summary>Tries to get the <see cref="Rune"/> that begins at <paramref name="index"/>.</summary>
    public bool TryGetRuneAt(int index, out Rune value)
    {
        if ((uint)index >= (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(index), "Index was out of range. Must be non-negative and less than the size of the collection.");
        char c = this[index];
        if (!char.IsSurrogate(c))
        {
            value = new Rune(c);
            return true;
        }
        if (char.IsHighSurrogate(c) && index + 1 < _length)
        {
            char low = this[index + 1];
            if (char.IsLowSurrogate(low))
            {
                value = new Rune(c, low);
                return true;
            }
        }
        value = default;
        return false;
    }

    /// <summary>Returns an enumeration of the text's <see cref="Rune"/> values. Invalid UTF-16 yields <see cref="Rune.ReplacementChar"/>.</summary>
    public StringletBuilderRuneEnumerator EnumerateRunes() => new(this);
}

/// <summary>Enumerates the <see cref="Rune"/> values of a <see cref="StringletBuilder"/>'s text.</summary>
public struct StringletBuilderRuneEnumerator : IEnumerable<Rune>, IEnumerator<Rune>
{
    private readonly StringletBuilder _builder;
    private int _next;
    private Rune _current;

    internal StringletBuilderRuneEnumerator(StringletBuilder builder)
    {
        _builder = builder;
        _next = 0;
        _current = default;
    }

    /// <summary>Returns this enumerator, so it can be used in <c>foreach</c>.</summary>
    public readonly StringletBuilderRuneEnumerator GetEnumerator() => this;

    /// <summary>Advances to the next <see cref="Rune"/>.</summary>
    public bool MoveNext()
    {
        int length = _builder.Length;
        if (_next >= length)
        {
            _current = default;
            return false;
        }
        char c = _builder[_next];
        if (!char.IsSurrogate(c))
        {
            _current = new Rune(c);
            _next++;
        }
        else if (char.IsHighSurrogate(c) && _next + 1 < length && char.IsLowSurrogate(_builder[_next + 1]))
        {
            _current = new Rune(c, _builder[_next + 1]);
            _next += 2;
        }
        else
        {
            _current = Rune.ReplacementChar;
            _next++;
        }
        return true;
    }

    /// <summary>The current <see cref="Rune"/>.</summary>
    public readonly Rune Current => _current;

    readonly object IEnumerator.Current => _current;

    readonly IEnumerator<Rune> IEnumerable<Rune>.GetEnumerator() => this;

    readonly IEnumerator IEnumerable.GetEnumerator() => this;

    void IEnumerator.Reset()
    {
        _next = 0;
        _current = default;
    }

    readonly void IDisposable.Dispose()
    {
    }
}
#endif
