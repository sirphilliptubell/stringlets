#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>How far these searches read four characters at a time before they go on with <c>IndexOf</c>, which is vectorized.</summary>
    private const int PinnedSeparatorScan = 128;

    /// <summary>When a separator's first character turns up again within this many, vectorized searches for it don't pay.</summary>
    private const int PinnedSeparatorDense = 64;

    /// <summary>Nor is changing to another search worth it for this many characters or fewer.</summary>
    private const int PinnedSeparatorRest = 256;

    /// <summary>The same for two or three separators, which cost more per character here than there.</summary>
    private const int PinnedAnyScan = 64;

    // The next separator on .NET Framework, where getting a portable span over the string takes longer than reading a short
    // piece from the pinned string. Each returns the index in this view of the first separator at or after `from`, or -1.
    // The fields are copied to locals and checked against their own string, so a torn view can't read past it.

    internal unsafe int FindPinned(char separator, int from)
    {
        string text = _value!;
        int start = _start, length = _length;
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)from > (uint)length) ThrowHelper.ThrowArgumentOutOfRange(nameof(from));
        int end = length - from > PinnedSeparatorScan ? from + PinnedSeparatorScan : length;
        fixed (char* p = text)
        {
            char* s = p + start;
            int i = from;
            ulong sought = separator * EachChar;
            while (i < end)
            {
                // (x - EachChar) & ~x has a character's top bit set only when some character of x is 0.
                for (; end - i >= 4; i += 4)
                {
                    ulong x = *(ulong*)(s + i) ^ sought;
                    if (((x - EachChar) & ~x & ~LowBits) != 0) break;
                }
                int stop = end - i < 4 ? end : i + 4;
                for (; i < stop; i++)
                {
                    if (s[i] == separator) return i;
                }
            }
            return i == length ? -1 : IndexOfPinned(s, i, length, separator);
        }
    }

    /// <summary>Two or three separators; with two, <paramref name="c"/> repeats one of them.</summary>
    internal unsafe int FindPinned(char a, char b, char c, int from)
    {
        string text = _value!;
        int start = _start, length = _length;
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)from > (uint)length) ThrowHelper.ThrowArgumentOutOfRange(nameof(from));
        int end = length - from > PinnedAnyScan ? from + PinnedAnyScan : length;
        fixed (char* p = text)
        {
            char* s = p + start;
            int i = from;
            ulong allA = a * EachChar, allB = b * EachChar, allC = c * EachChar;
            while (i < end)
            {
                // (x - EachChar) & ~x has a character's top bit set only when some character of x is 0.
                for (; end - i >= 4; i += 4)
                {
                    ulong u = *(ulong*)(s + i), x = u ^ allA, y = u ^ allB, z = u ^ allC;
                    if (((((x - EachChar) & ~x) | ((y - EachChar) & ~y) | ((z - EachChar) & ~z)) & ~LowBits) != 0) break;
                }
                int stop = end - i < 4 ? end : i + 4;
                for (; i < stop; i++)
                {
                    char v = s[i];
                    if (v == a || v == b || v == c) return i;
                }
            }
            return i == length ? -1 : IndexOfAnyPinned(s, i, length, a, b, c);
        }
    }

    /// <summary>A separator string of at least one character, compared ordinally.</summary>
    internal unsafe int FindPinned(in Stringlet separator, int from)
    {
        string sought = separator._value!;
        int soughtStart = separator._start, soughtLength = separator._length;
        string text = _value!;
        int start = _start, length = _length;
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)from > (uint)length) ThrowHelper.ThrowArgumentOutOfRange(nameof(from));
        CheckRange(sought, soughtStart, soughtLength);
        int starts = length - soughtLength + 1; // positions a separator can start at
        fixed (char* p = text)
        fixed (char* q = sought)
        {
            char* s = p + start, t = q + soughtStart;
            char first = *t;
            int i = from;
            ulong all = first * EachChar;
            while (i < starts)
            {
                int end = starts - i > PinnedSeparatorScan ? i + PinnedSeparatorScan : starts;
                while (i < end)
                {
                    // (x - EachChar) & ~x has a character's top bit set only when some character of x is 0.
                    for (; end - i >= 4; i += 4)
                    {
                        ulong x = *(ulong*)(s + i) ^ all;
                        if (((x - EachChar) & ~x & ~LowBits) != 0) break;
                    }
                    int stop = end - i < 4 ? end : i + 4;
                    for (; i < stop; i++)
                    {
                        if (s[i] == first && s[i + soughtLength - 1] == t[soughtLength - 1] && SameChars(s + i, t, soughtLength)) return i;
                    }
                }
                if (i >= starts) break;
                int next = IndexOfPinned(s, i, starts, first);
                if (next < 0 || SameChars(s + next, t, soughtLength)) return next;
                // The first character is common here: a search that compares every character is faster from now on.
                if (next - i < PinnedSeparatorDense && starts - next > PinnedSeparatorRest) return IndexOfPinned(s, next + 1, length, t, soughtLength);
                i = next + 1;
            }
            return -1;
        }
    }

    /// <summary>The next white-space character, read with the string's own bounds checks.</summary>
    internal int FindWhiteSpace(int from)
    {
        string text = _value!;
        int start = _start;
        for (int i = start + from, end = start + _length; i < end; i++)
        {
            char c = text[i];
            // Above the space the first is U+0085.
            if (c <= ' ' ? c == ' ' || (uint)(c - '\t') <= '\r' - '\t' : c >= '\u0085' && char.IsWhiteSpace(c)) return i - start;
        }
        return -1;
    }

    // Out of line, so the searches above have no span locals for .NET Framework to clear on every call. The caller has
    // pinned and checked s[0..end].

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int IndexOfPinned(char* s, int from, int end, char separator)
    {
        int found = new ReadOnlySpan<char>(s + from, end - from).IndexOf(separator);
        return found < 0 ? -1 : from + found;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int IndexOfPinned(char* s, int from, int end, char* sought, int soughtLength)
    {
        int found = new ReadOnlySpan<char>(s + from, end - from).IndexOf(new ReadOnlySpan<char>(sought, soughtLength));
        return found < 0 ? -1 : from + found;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int IndexOfAnyPinned(char* s, int from, int end, char a, char b, char c)
    {
        var rest = new ReadOnlySpan<char>(s + from, end - from);
        int found = b == c ? rest.IndexOfAny(a, b) : rest.IndexOfAny(a, b, c);
        return found < 0 ? -1 : from + found;
    }
}

// These two constructors take the views by reference: .NET Framework copies each one otherwise, even when it inlines the call.

public readonly partial struct SplitEnumerable
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SplitEnumerable(in Stringlet source, SplitMode mode, char c, object? any, in Stringlet separator, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _any = any;
        _separator = separator;
        _count = count;
        _options = options;
    }
}

public partial struct SplitEnumerator
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SplitEnumerator(in Stringlet source, SplitMode mode, char c, object? any, in Stringlet separator, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _any = any;
        _separator = separator;
        _count = count;
        _removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
        _trim = (options & Stringlet.TrimEntriesOption) != 0;
        _direct = (mode is SplitMode.Char or SplitMode.AnyChar or SplitMode.String) && !_trim && count == int.MaxValue;
        _position = 0;
        _emitted = 0;
        _state = 0;
        _pieceText = null;
        _pieceStart = 0;
        _pieceLength = 0;
    }

    /// <summary>The next separator of the general path. The netstandard2.0 build on .NET Core goes on using spans.</summary>
    private readonly int FindOnFramework(int from, out int length) =>
        DictionaryHashing.RuntimeHashes ? FindSeparator(from, out length) : FindSeparatorFramework(from, out length);

    /// <summary>Advances to the next piece.</summary>
    public bool MoveNext()
    {
        // The other cases in methods of their own: .NET Framework clears a method's locals on every call.
        if (!_direct || _state > 1 || _source.Length == 0 || DictionaryHashing.RuntimeHashes) return MoveNextGeneral();
        if (_state == 0)
        {
            _state = 1;
            _pieceText = _source.OriginalString;
        }
        while (true)
        {
            int from = _position, separator, separatorLength = 1;
            if (_mode == SplitMode.Char)
            {
                separator = _source.FindPinned(_char, from);
            }
            else if (_mode == SplitMode.String)
            {
                separator = _source.FindPinned(_separator, from);
                separatorLength = _separator.Length;
            }
            else
            {
                separator = FindAnyCharFramework(from);
            }
            if (separator < 0) return EmitLast();
            _position = separator + separatorLength;
            if (separator != from || !_removeEmpty)
            {
                _pieceStart = _source.Start + from;
                _pieceLength = separator - from;
                return true;
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool MoveNextGeneral()
    {
        switch (_state)
        {
            case 0:
                if (_count <= 1 || _source.Length == 0 || _mode == SplitMode.None) return SoleValue(_count);
                int first = FindOnFramework(0, out int firstLength);
                if (first < 0) return SoleValue(1);
                _state = 1;
                _pieceText = _source.OriginalString;
                return NextPiece(first, firstLength);
            case 1:
                return NextPiece(NotSearched, 0);
            default:
                return End();
        }
    }

    /// <summary><see cref="FindSeparator"/>, from the pinned string where it can be.</summary>
    private readonly int FindSeparatorFramework(int from, out int length)
    {
        switch (_mode)
        {
            case SplitMode.Char:
                length = 1;
                return _source.FindPinned(_char, from);
            case SplitMode.AnyChar:
                length = 1;
                return FindAnyCharFramework(from);
            case SplitMode.String:
                length = _separator.Length;
                return _source.FindPinned(_separator, from);
            case SplitMode.WhiteSpace:
                length = 1;
                return _source.FindWhiteSpace(from);
            default:
                return FindSeparator(from, out length);
        }
    }

    // Out of line, so the search above stays small.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private readonly int FindAnyCharFramework(int from)
    {
        var chars = (char[])_any!;
        return chars.Length <= 3 ? _source.FindPinned(chars[0], chars[1], chars[chars.Length - 1], from) : FindSeparator(from, out _);
    }
}
#endif
