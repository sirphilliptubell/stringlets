#if NET10_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <inheritdoc cref="TryBetweenFrom(int, char, char, Keep, out Stringlet, out int)"/>
    internal bool TryBetweenFrom(int start, in Stringlet left, in Stringlet right, StringComparison comparisonType, Keep keep, out Stringlet result, out int next)
    {
        if (FindBetween(start, left, right, comparisonType, keep, out int first, out int length, out next))
        {
            result = SliceUnchecked(first, length);
            return true;
        }
        result = SliceUnchecked(_length, 0);
        return false;
    }

    /// <summary>
    /// The positions <see cref="TryBetweenFrom(int, in Stringlet, in Stringlet, StringComparison, Keep, out Stringlet, out int)"/>
    /// finds, without building the view, so <see cref="BetweenEnumerator"/> writes its current view once. The delimiters
    /// come by reference rather than as copies. (On .NET 8 this made ignoring case slower at 32 and 256 characters, so
    /// there <c>TryBetweenFrom</c> in Stringlet.Between.cs stays as it was.)
    /// </summary>
    internal bool FindBetween(int start, in Stringlet left, in Stringlet right, StringComparison comparisonType, Keep keep, out int first, out int length, out int next)
    {
        // Under Ordinal and OrdinalIgnoreCase a match is as long as the delimiter, so two searches give the positions
        // directly, without the intermediate views of two splits (change perf-parity-round-1). A kept delimiter is the
        // source's text.
        int l = left._length == 0 ? 0 : SliceUnchecked(start).FindDelimiter(DelimiterOf(left), comparisonType);
        if (l >= 0)
        {
            int from = start + l + left._length;
            int r = right._length == 0 ? 0 : SliceUnchecked(from).FindDelimiter(DelimiterOf(right), comparisonType);
            if (r >= 0)
            {
                int innerEnd = from + r;
                next = innerEnd + right._length;
                first = (keep & Keep.Left) != 0 ? from - left._length : from;
                length = ((keep & Keep.Right) != 0 ? next : innerEnd) - first;
                return true;
            }
        }
        first = length = 0;
        next = _length;
        return false;
    }
}
#endif
