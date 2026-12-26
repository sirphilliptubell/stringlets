#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // .NET Framework: the searches read the pinned string, and the delimiters travel by reference, since passing two views by
    // value costs 8 to 10 ns there.

    /// <summary>Characters this near are found by <see cref="TryBetweenPinned"/>, and farther ones with <c>IndexOf</c>.</summary>
    internal const int PinnedBetween = 24;

    /// <summary>After this many characters without a delimiter, the search goes on with <c>IndexOf</c>, which is vectorized.</summary>
    private const int DelimiterScan = 24;

    /// <summary>
    /// <see cref="TryBetweenFrom(int, char, char, Keep, out Stringlet, out int)"/> for text that isn't empty and delimiters that
    /// are mostly near, as they are when all of them are enumerated.
    /// </summary>
    internal bool TryBetweenPinned(int start, char left, char right, Keep keep, out Stringlet result, out int next)
    {
        int l = FindNear(left, start);
        if (l >= 0)
        {
            int r = FindNear(right, l + 1);
            if (r >= 0)
            {
                next = r + 1;
                int first = (keep & Keep.Left) != 0 ? l : l + 1;
                result = SliceUnchecked(first, ((keep & Keep.Right) != 0 ? next : r) - first);
                return true;
            }
        }
        result = SliceUnchecked(_length, 0);
        next = _length;
        return false;
    }

    private unsafe int FindNear(char value, int from)
    {
        string text = _value!;
        int start = _start, length = _length;
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)from > (uint)length) ThrowHelper.ThrowArgumentOutOfRange(nameof(from));
        int end = length - from > DelimiterScan ? from + DelimiterScan : length;
        fixed (char* p = text)
        {
            char* s = p + start;
            int i = from;
            for (; i < end; i++)
            {
                if (s[i] == value) return i;
            }
            return i == length ? -1 : IndexOfPinned(s, i, length, value);
        }
    }

    /// <inheritdoc cref="TryBetweenFrom(int, char, char, Keep, out Stringlet, out int)"/>
    internal bool TryBetweenFrom(int start, in Stringlet left, in Stringlet right, StringComparison comparisonType, Keep keep, out Stringlet result, out int next)
    {
        // Under Ordinal and OrdinalIgnoreCase a match is as long as the delimiter.
        int l = left._length == 0 ? start : FindText(left, start, comparisonType);
        if (l >= 0)
        {
            int from = l + left._length;
            int r = right._length == 0 ? from : FindText(right, from, comparisonType);
            if (r >= 0)
            {
                next = r + right._length;
                int first = (keep & Keep.Left) != 0 ? l : from;
                result = SliceUnchecked(first, ((keep & Keep.Right) != 0 ? next : r) - first);
                return true;
            }
        }
        result = SliceUnchecked(_length, 0);
        next = _length;
        return false;
    }

    private int FindText(in Stringlet value, int from, StringComparison comparisonType)
    {
        if (value._length > _length - from) return -1;
        return comparisonType == StringComparison.Ordinal ? IndexOfOrdinalInRange(value, from, _length - from) : IndexOfIgnoreCaseInRange(value, from, _length - from);
    }
}

public readonly partial struct BetweenEnumerable
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal BetweenEnumerable(in Stringlet source, in Stringlet left, in Stringlet right, StringComparison comparison, Keep keep)
    {
        _keep = keep;
        _source = source;
        _left = left;
        _right = right;
        _leftChar = _rightChar = default;
        _comparison = comparison;
        _chars = false;
    }
}

public partial struct BetweenEnumerator
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal BetweenEnumerator(in Stringlet source, in Stringlet left, in Stringlet right, char leftChar, char rightChar, StringComparison comparison, bool chars, Keep keep)
    {
        _keep = keep;
        _source = source;
        _left = left;
        _right = right;
        _leftChar = leftChar;
        _rightChar = rightChar;
        _comparison = comparison;
        _chars = chars;
        _position = 0;
        _current = default;
    }
}
#endif
