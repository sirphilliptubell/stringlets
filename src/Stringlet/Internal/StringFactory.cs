using System;
using System.Buffers;

namespace Stringlets;

/// <summary>Fills a newly allocated string's characters.</summary>
internal delegate void StringFiller<TState>(Span<char> destination, TState state);

internal static class StringFactory
{
    internal const int StackLimit = 256;

#if NET6_0_OR_GREATER
    /// <summary>Allocates a string of <paramref name="length"/> characters and lets <paramref name="filler"/> write them.</summary>
    /// <remarks>Calls <see cref="string.Create{TState}(int, TState, SpanAction{char, TState})"/> directly: one delegate, no wrapping state.</remarks>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static string Create<TState>(int length, TState state, SpanAction<char, TState> filler) =>
        length == 0 ? string.Empty : string.Create(length, state, filler);
#else
    /// <summary>Allocates a string of <paramref name="length"/> characters and lets <paramref name="filler"/> write them.</summary>
    /// <remarks>
    /// Writes into the new string itself, which nothing else can see yet, instead of filling a zeroed stack buffer and
    /// copying it (change perf-parity-round-1); <see cref="Stringlet.ToString(Casing)"/> does the same.
    /// </remarks>
    public static string Create<TState>(int length, TState state, StringFiller<TState> filler)
    {
        if (length == 0) return string.Empty;
        string result = new('\0', length);
        filler(System.Runtime.InteropServices.MemoryMarshal.AsMemory(result.AsMemory()).Span, state);
        return result;
    }
#endif

    /// <summary>
    /// Allocates a string of <paramref name="length"/> characters (at least one) and returns its characters for the
    /// caller to fill before the string is seen by anyone else. For results built from spans or views, which cannot be
    /// <c>string.Create</c> state before .NET 9: one allocation and one write, no pooled buffer and no second copy
    /// (change perf-parity-round-1).
    /// </summary>
    public static string AllocateForFill(int length, out Span<char> destination)
    {
#if NET6_0_OR_GREATER
        string result = string.Create(length, 0, static (_, _) => { });
        destination = System.Runtime.InteropServices.MemoryMarshal.CreateSpan(
            ref System.Runtime.InteropServices.MemoryMarshal.GetReference(result.AsSpan()), length);
#else
        string result = new('\0', length);
        destination = System.Runtime.InteropServices.MemoryMarshal.AsMemory(result.AsMemory()).Span;
#endif
        return result;
    }

    /// <summary>
    /// Copies <paramref name="source"/> to the start of <paramref name="destination"/>, which must be at least as long.
    /// On .NET Framework, with <c>STRINGLET_UNSAFE</c>, through <c>Buffer.MemoryCopy</c>: a portable span copy is a
    /// managed loop there. Both spans are already checked, and the copy is bounded by the destination's length.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static void Copy(ReadOnlySpan<char> source, Span<char> destination)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            CopyFramework(source, destination);
            return;
        }
#endif
        source.CopyTo(destination);
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    private static unsafe void CopyFramework(ReadOnlySpan<char> source, Span<char> destination)
    {
        if (source.IsEmpty) return;
        fixed (char* from = source)
        fixed (char* to = destination)
        {
            Buffer.MemoryCopy(from, to, (long)destination.Length * sizeof(char), (long)source.Length * sizeof(char));
        }
    }
#endif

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

#if NET8_0_OR_GREATER
    /// <summary>Lets <paramref name="value"/> write its text into the room that is left; false if it doesn't.</summary>
    public bool TryAppend(ISpanFormattable value, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        Span<char> room = _chars.Slice(_pos);
        if (!value.TryFormat(room, out int written, format, provider) || (uint)written > (uint)room.Length) return false;
        _pos += written;
        return true;
    }
#endif

#if NET8_0_OR_GREATER
    /// <summary>Pads what follows <paramref name="start"/> with spaces to <paramref name="width"/>: before it, or after it when negative.</summary>
    public void Pad(int start, int width)
    {
        int length = _pos - start, spaces = Math.Abs(width) - length;
        if (spaces <= 0) return;
        if (_pos > _chars.Length - spaces) Grow(spaces);
        Span<char> room = _chars.Slice(start, length + spaces);
        if (width > 0) room.Slice(0, length).CopyTo(room.Slice(spaces));
        room.Slice(width > 0 ? 0 : length, spaces).Fill(' ');
        _pos += spaces;
    }
#endif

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
