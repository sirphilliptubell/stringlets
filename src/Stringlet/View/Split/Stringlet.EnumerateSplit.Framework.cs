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
    internal SplitEnumerable(in Stringlet source, SplitMode mode, char c, char[]? chars, in Stringlet separator, Stringlet[]? separators, string?[]? stringSeparators, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _chars = chars;
        _separator = separator;
        _separators = separators;
        _stringSeparators = stringSeparators;
        _count = count;
        _options = options;
    }
}

public partial struct SplitEnumerator
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SplitEnumerator(in Stringlet source, SplitMode mode, char c, char[]? chars, in Stringlet separator, Stringlet[]? separators, string?[]? stringSeparators, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _chars = chars;
        _separator = separator;
        _separators = separators;
        _stringSeparators = stringSeparators;
        _count = count;
        _removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
        _trim = (options & Stringlet.TrimEntriesOption) != 0;
        _direct = mode == SplitMode.Char && !_trim && count == int.MaxValue;
        _position = 0;
        _emitted = 0;
        _state = 0;
        _current = default;
        _scan = 0;
    }

    /// <summary>The next separator of the general path. The netstandard2.0 build on .NET Core goes on using spans.</summary>
    private readonly int FindOnFramework(int from, out int length) =>
        DictionaryHashing.RuntimeHashes ? FindSeparator(from, out length) : FindSeparatorFramework(from, out length);

    /// <summary><see cref="NextCharSeparator"/>, from the pinned string.</summary>
    private int NextCharSeparatorFramework()
    {
        int found = _source.FindPinned(_char, _scan);
        _scan = found < 0 ? _source.Length : found + 1;
        return found;
    }

    /// <summary><see cref="FindSeparator"/>, from the pinned string where it can be.</summary>
    private readonly int FindSeparatorFramework(int from, out int length)
    {
        switch (_mode)
        {
            case SplitMode.Char:
                length = 1;
                return _source.FindPinned(_char, from);
            case SplitMode.AnyChar when _chars!.Length <= 3:
                length = 1;
                return _source.FindPinned(_chars[0], _chars[1], _chars[_chars.Length - 1], from);
            case SplitMode.String:
                length = _separator.Length;
                return _source.FindPinned(_separator, from);
            default:
                return FindSeparator(from, out length);
        }
    }
}
#endif
