#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>How many matches are kept on the stack; any more go to a pooled array.</summary>
    private const int StackMatches = 16;

    /// <summary>Up to this many characters, a loop copies a piece of the text, four at a time, faster than <c>Buffer.MemoryCopy</c>.</summary>
    private const int ShortReplaceCopy = 32;

    /// <summary>The same for the new value, which is copied one character at a time.</summary>
    private const int ShortNewValueCopy = 16;

    /// <summary>
    /// Above this length, one character is replaced by <see cref="ReplaceCharLong"/>, which looks at how common the matches are first.
    /// Up to it, <see cref="ReplaceStringFrom"/> is level or faster in nearly any text.
    /// </summary>
    private const int LongReplaceChar = 1200;

    /// <summary>In long text, the matches are counted in this many characters, from the first match on.</summary>
    private const int MatchSample = 128;

    /// <summary>
    /// With up to this many matches in the sample, about one in 40 characters, the vectorized searches over spans win; with more,
    /// <see cref="ReplaceStringFrom"/> does.
    /// </summary>
    private const int RareMatches = 3;

    /// <summary>From this length, the first match of one character is searched for with <c>IndexOf</c> at once.</summary>
    private const int LongFirstMatch = 112;

    /// <summary>
    /// Replace(string, string) on .NET Framework, from the pinned strings: finds the matches, then writes the result once.
    /// The three ranges are checked against the strings held in locals: the text's and the old value's by the searches,
    /// which all see the same copies of the views. <paramref name="oldValue"/> isn't empty.
    /// </summary>
    private Stringlet ReplaceStringFramework(in Stringlet oldValue, in Stringlet newValue)
    {
        if (_length < oldValue._length) return this;
        if (oldValue._length == 1 && _length > LongReplaceChar) return ReplaceCharLong(oldValue, newValue);
        int first = oldValue._length == 1 ? FirstMatch(oldValue._value![oldValue._start]) : FindPinned(oldValue, 0);
        // The rest is a method of its own, so text without a match doesn't pay for its stack buffer.
        return first < 0 ? this : ReplaceStringFrom(first, oldValue, newValue);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private Stringlet ReplaceCharLong(in Stringlet oldValue, in Stringlet newValue)
    {
        char oldChar = oldValue._value![oldValue._start];
        ReadOnlySpan<char> src = AsSpan();
        int first = src.IndexOf(oldChar);
        if (first < 0) return this;
        return AreMatchesCommon(src.Slice(first), oldChar) ? ReplaceStringFrom(first, oldValue, newValue) : ReplaceChar(src, oldChar, oldChar, newValue);
    }

    private static unsafe bool AreMatchesCommon(ReadOnlySpan<char> fromFirst, char oldChar)
    {
        if (!Vector.IsHardwareAccelerated) return false;
        fixed (char* p = fromFirst) return CountSeparators(p, Math.Min(fromFirst.Length, MatchSample), oldChar, oldChar, oldChar) > RareMatches;
    }

    private unsafe int FirstMatch(char oldChar)
    {
        string text = _value!;
        int start = _start, length = _length;
        if (length < LongFirstMatch) return FindPinned(oldChar, 0);
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        fixed (char* p = text) return IndexOfPinned(p + start, 0, length, oldChar);
    }

    private unsafe Stringlet ReplaceStringFrom(int first, in Stringlet oldValue, in Stringlet newValue)
    {
        string? text = _value, newText = newValue._value;
        int start = _start, length = _length, newStart = newValue._start, newLength = newValue._length, oldLength = oldValue._length;
        Stringlet view = CreateUnchecked(text, start, length), old = CreateUnchecked(oldValue._value, oldValue._start, oldLength);
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || first > length - oldLength)
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(first));
        }
        if (newLength != 0 && (newText is null || (uint)newStart > (uint)newText.Length || (uint)newLength > (uint)(newText.Length - newStart)))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(newValue));
        }

        int* found = stackalloc int[StackMatches];
        int[]? more = null;
        int count = 0;
        for (int at = first; at >= 0; at = view.FindMatch(old, at + oldLength))
        {
            if (count < StackMatches)
            {
                found[count] = at;
            }
            else
            {
                if (more is null || count - StackMatches == more.Length) more = GrowMatches(more);
                more[count - StackMatches] = at;
            }
            count++;
        }
        long total = length + (long)(newLength - oldLength) * count;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        if (total == 0) return new Stringlet(string.Empty);

        string result = new('\0', (int)total);
        fixed (char* p = text)
        fixed (char* q = newText)
        fixed (char* destination = result)
        {
            char* s = p + start, r = q + newStart, d = destination;
            int from = 0;
            for (int k = 0; k <= count; k++)
            {
                int at = k == count ? length : k < StackMatches ? found[k] : more![k - StackMatches];
                int size = at - from;
                if (size <= ShortReplaceCopy)
                {
                    char* t = s + from;
                    for (; size >= 4; size -= 4, t += 4, d += 4) *(ulong*)d = *(ulong*)t;
                    for (; size > 0; size--) *d++ = *t++;
                }
                else
                {
                    Buffer.MemoryCopy(s + from, d, (long)size * sizeof(char), (long)size * sizeof(char));
                    d += size;
                }
                if (k == count) break;
                if (newLength <= ShortNewValueCopy)
                {
                    for (int i = 0; i < newLength; i++) *d++ = r[i];
                }
                else
                {
                    Buffer.MemoryCopy(r, d, (long)newLength * sizeof(char), (long)newLength * sizeof(char));
                    d += newLength;
                }
                from = at + oldLength;
            }
        }
        if (more is not null) ArrayPool<int>.Shared.Return(more);
        return new Stringlet(result);
    }

    private static int[] GrowMatches(int[]? matches)
    {
        if (matches is null) return ArrayPool<int>.Shared.Rent(256);
        int[] larger = ArrayPool<int>.Shared.Rent(matches.Length * 2);
        Array.Copy(matches, larger, matches.Length);
        ArrayPool<int>.Shared.Return(matches);
        return larger;
    }

    private int FindMatch(in Stringlet old, int from) => old._length == 1 ? FindPinned(old._value![old._start], from) : FindPinned(old, from);

    /// <summary>
    /// Replace ignoring case when <paramref name="oldValue"/>, which isn't empty, is ASCII; otherwise returns false, because
    /// runtimes fold other characters in different ways.
    /// </summary>
    private unsafe bool TryReplaceIgnoreCaseFramework(in Stringlet oldValue, in Stringlet newValue, out Stringlet result)
    {
        // Copies, so the text that is searched is the one that was checked, even if a view is torn.
        Stringlet view = this, old = oldValue;
        result = view;
        if (view._length < old._length) return true;
        CheckRange(old._value!, old._start, old._length);
        fixed (char* q = old._value)
        {
            if (!IsAsciiPinned(q + old._start, old._length)) return false;
        }
        view.TryIndexOfIgnoreCaseFramework(old, 0, view._length, out int first);
        if (first < 0) return true;
        result = ReplaceIgnoreCaseFrom(first, view, old, newValue);
        return true;
    }

    /// <summary>
    /// The matches from <paramref name="first"/> on replaced. The search has checked the view's range against its
    /// string; the new value's is checked here.
    /// </summary>
    private static unsafe Stringlet ReplaceIgnoreCaseFrom(int first, in Stringlet view, in Stringlet old, in Stringlet newValue)
    {
        string newText = newValue._value ?? string.Empty;
        int length = view._length, oldLength = old._length, newStart = newValue._start, newLength = newValue._length;
        CheckRange(newText, newStart, newLength);
        int* found = stackalloc int[StackMatches];
        int[]? more = null;
        int count = 0;
        for (int at = first; at >= 0;)
        {
            if (count < StackMatches)
            {
                found[count] = at;
            }
            else
            {
                if (more is null || count - StackMatches == more.Length) more = GrowMatches(more);
                more[count - StackMatches] = at;
            }
            count++;
            int next = at + oldLength;
            view.TryIndexOfIgnoreCaseFramework(old, next, length - next, out at);
        }
        long total = length + (long)(newLength - oldLength) * count;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        if (total == 0) return new Stringlet(string.Empty);

        string result = new('\0', (int)total);
        fixed (char* p = view._value)
        fixed (char* q = newText)
        fixed (char* destination = result)
        {
            char* s = p + view._start, d = destination;
            int from = 0;
            for (int k = 0; k < count; k++)
            {
                int at = k < StackMatches ? found[k] : more![k - StackMatches];
                PinnedCopy.Copy(s + from, d, at - from);
                d += at - from;
                PinnedCopy.Copy(q + newStart, d, newLength);
                d += newLength;
                from = at + oldLength;
            }
            PinnedCopy.Copy(s + from, d, length - from);
        }
        if (more is not null) ArrayPool<int>.Shared.Return(more);
        return new Stringlet(result);
    }
}
#endif
