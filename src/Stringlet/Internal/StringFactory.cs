using System;
using System.Buffers;

namespace Stringlets;

/// <summary>Fills a newly allocated string's characters.</summary>
internal delegate void StringFiller<TState>(Span<char> destination, TState state);

internal static class StringFactory
{
    internal const int StackLimit = 256;

    /// <summary>Allocates a string of <paramref name="length"/> characters and lets <paramref name="filler"/> write them.</summary>
    public static string Create<TState>(int length, TState state, StringFiller<TState> filler)
    {
        if (length == 0) return string.Empty;
#if NET6_0_OR_GREATER
        return string.Create(length, (state, filler), static (span, s) => s.filler(span, s.state));
#else
        char[]? rented = null;
        Span<char> buffer = length <= StackLimit
            ? stackalloc char[StackLimit]
            : (rented = ArrayPool<char>.Shared.Rent(length));
        buffer = buffer.Slice(0, length);
        filler(buffer, state);
        string result = buffer.ToString();
        if (rented is not null) ArrayPool<char>.Shared.Return(rented);
        return result;
#endif
    }

    /// <summary>Creates a string holding <paramref name="chars"/>.</summary>
    public static string FromSpan(ReadOnlySpan<char> chars)
    {
        if (chars.IsEmpty) return string.Empty;
#if NET6_0_OR_GREATER
        return new string(chars);
#else
        return chars.ToString();
#endif
    }
}

/// <summary>A growable character buffer that starts on the stack or a pooled array.</summary>
internal ref struct CharBuffer
{
    private char[]? _rented;
    private Span<char> _chars;
    private int _pos;

    public CharBuffer(Span<char> initial)
    {
        _rented = null;
        _chars = initial;
        _pos = 0;
    }

    public CharBuffer(int capacity)
    {
        _rented = ArrayPool<char>.Shared.Rent(capacity);
        _chars = _rented;
        _pos = 0;
    }

    public readonly int Length => _pos;

    public readonly ReadOnlySpan<char> AsSpan() => _chars.Slice(0, _pos);

    public void Append(char c)
    {
        if (_pos >= _chars.Length) Grow(1);
        _chars[_pos++] = c;
    }

    public void Append(ReadOnlySpan<char> value)
    {
        if (_pos > _chars.Length - value.Length) Grow(value.Length);
        value.CopyTo(_chars.Slice(_pos));
        _pos += value.Length;
    }

    private void Grow(int additional)
    {
        int newCapacity = Math.Max(_pos + additional, Math.Max(_chars.Length * 2, 16));
        char[] next = ArrayPool<char>.Shared.Rent(newCapacity);
        _chars.Slice(0, _pos).CopyTo(next);
        char[]? toReturn = _rented;
        _chars = _rented = next;
        if (toReturn is not null) ArrayPool<char>.Shared.Return(toReturn);
    }

    public override readonly string ToString() => StringFactory.FromSpan(AsSpan());

    public void Dispose()
    {
        char[]? toReturn = _rented;
        this = default;
        if (toReturn is not null) ArrayPool<char>.Shared.Return(toReturn);
    }
}

/// <summary>A growable list of ints that starts on the stack.</summary>
internal ref struct IntBuffer
{
    private int[]? _rented;
    private Span<int> _items;
    private int _count;

    public IntBuffer(Span<int> initial)
    {
        _rented = null;
        _items = initial;
        _count = 0;
    }

    public readonly int Count => _count;

    public readonly ReadOnlySpan<int> AsSpan() => _items.Slice(0, _count);

    public void Add(int value)
    {
        if (_count >= _items.Length)
        {
            int[] next = ArrayPool<int>.Shared.Rent(Math.Max(_items.Length * 2, 16));
            _items.Slice(0, _count).CopyTo(next);
            int[]? toReturn = _rented;
            _items = _rented = next;
            if (toReturn is not null) ArrayPool<int>.Shared.Return(toReturn);
        }
        _items[_count++] = value;
    }

    public void Dispose()
    {
        int[]? toReturn = _rented;
        this = default;
        if (toReturn is not null) ArrayPool<int>.Shared.Return(toReturn);
    }
}
