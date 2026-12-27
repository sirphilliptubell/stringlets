#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Split without options on .NET Framework, where searching a portable span costs a call per piece and building the
// enumerable and the position buffer costs more than a short text's whole split. Each method reads the pinned string
// twice: once to count the separators, once to fill an array of exactly the right size. The range is checked against the
// string held in the parameter, so a torn view can't read past it.
public readonly partial struct Stringlet
{
    /// <summary>
    /// Text shorter than this is split here at a string without the empty pieces. In longer text with few separators the array builder's
    /// <c>IndexOf</c>, which is vectorized, wins (<c>ATTEMPTS.Framework.md</c>).
    /// </summary>
    private const int PinnedSplit = 72;

    /// <summary>The same for a string, keeping the empty pieces.</summary>
    private const int PinnedSplitText = 86;

    /// <summary>The same for one character without the empty pieces, with a count above <see cref="PinnedSplitFew"/>.</summary>
    private const int PinnedSplitCount = 56;

    /// <summary>
    /// From this length on, text is split at every occurrence of one character by <see cref="SplitCounted"/>, unless vectors aren't
    /// hardware accelerated.
    /// </summary>
    private const int CountedSplit = 48;

    /// <summary>The same for one to three characters in an array, and for a string of two different characters.</summary>
    private const int CountedSplitAny = 40;

    /// <summary>The same for one to three characters with a count above <see cref="PinnedSplitFew"/>.</summary>
    private const int CountedSplitCount = 24;

    /// <summary>
    /// Text from this length on, and shorter than <see cref="NonEmptySplitEnd"/>, is split at one character by <see cref="SplitNonEmpty"/>;
    /// at two or three characters, text of any length.
    /// </summary>
    private const int NonEmptySplit = 48;

    private const int NonEmptySplitEnd = 192;

    /// <summary>The same for two or three separators.</summary>
    private const int PinnedSplitAny = 128;

    /// <summary>Up to this many pieces, text of any length is split here, since the rest of it isn't read.</summary>
    private const int PinnedSplitFew = 16;

    /// <summary>After this many characters without a separator, the search goes on with <c>IndexOf</c>, which is vectorized.</summary>
    private const int PinnedSplitScan = 32;

    internal static void CheckRange(string text, int start, int length)
    {
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
    }

    private static unsafe Stringlet[] SplitPinned(string text, int start, int length, char separator)
    {
        CheckRange(text, start, length);
        fixed (char* p = text)
        {
            char* s = p + start;
            int count = 0, from = 0, n = 0;
            for (int i = 0; i < length; i++)
            {
                if (s[i] == separator) count++;
            }
            var pieces = new Stringlet[count + 1];
            for (int i = 0; n < count; i++)
            {
                if (s[i] != separator) continue;
                pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + 1;
            }
            pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>Two or three separators; with two, <paramref name="c"/> repeats one of them.</summary>
    private static unsafe Stringlet[] SplitPinned(string text, int start, int length, char a, char b, char c)
    {
        CheckRange(text, start, length);
        fixed (char* p = text)
        {
            char* s = p + start;
            int count = 0, from = 0, n = 0;
            for (int i = 0; i < length; i++)
            {
                char x = s[i];
                if (x == a || x == b || x == c) count++;
            }
            var pieces = new Stringlet[count + 1];
            for (int i = 0; n < count; i++)
            {
                char x = s[i];
                if (x != a && x != b && x != c) continue;
                pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + 1;
            }
            pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>
    /// Splits longer text at one to three characters, some repeated when there are fewer. The separators are counted in vectors, and
    /// when there are few of them each is found with <c>IndexOf</c>. The last of <paramref name="limit"/> pieces holds the rest of the text.
    /// </summary>
    private static unsafe Stringlet[] SplitCounted(string text, int start, int length, char a, char b, char c, int limit = int.MaxValue)
    {
        CheckRange(text, start, length);
        fixed (char* p = text)
        {
            char* s = p + start;
            int count = Math.Min(CountSeparators(s, length, a, b, c), limit - 1);
            var pieces = new Stringlet[count + 1];
            int from = 0, n = 0;
            if (count < length / SplitSearchLength)
            {
                from = SplitBySearch(text, start, new ReadOnlySpan<char>(s, length), a, b, c, pieces);
                n = count;
            }
            for (int i = 0; n < count; i++)
            {
                char x = s[i];
                if (x != a && x != b && x != c) continue;
                pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + 1;
            }
            pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>When pieces are longer than this on average, the separators are found with <c>IndexOf</c>.</summary>
    private const int SplitSearchLength = 8;

    /// <summary>Writes every piece but the last, and returns where that one starts.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int SplitBySearch(string text, int start, ReadOnlySpan<char> rest, char a, char b, char c, Stringlet[] pieces)
    {
        int from = start;
        if (a == b && b == c)
        {
            for (int n = 0; n < pieces.Length - 1; n++)
            {
                int found = rest.IndexOf(a);
                pieces[n] = CreateUnchecked(text, from, found);
                rest = rest.Slice(found + 1);
                from += found + 1;
            }
            return from - start;
        }
        for (int n = 0; n < pieces.Length - 1; n++)
        {
            int found = b == c ? rest.IndexOfAny(a, b) : rest.IndexOfAny(a, b, c);
            pieces[n] = CreateUnchecked(text, from, found);
            rest = rest.Slice(found + 1);
            from += found + 1;
        }
        return from - start;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int CountSeparators(char* s, int length, char a, char b, char c)
    {
        int count = 0, i = 0;
        Vector<ushort> first = new(a), second = new(b), third = new(c);
        while (length - i >= Vector<ushort>.Count)
        {
            // Each lane counts down from 0, once per vector at most, so it can't pass 65535.
            int stop = Math.Min(length - i, Vector<ushort>.Count * ushort.MaxValue) + i - Vector<ushort>.Count;
            Vector<ushort> lanes = Vector<ushort>.Zero;
            for (; i <= stop; i += Vector<ushort>.Count)
            {
                Vector<ushort> x = Unsafe.ReadUnaligned<Vector<ushort>>(s + i);
                lanes -= Vector.Equals(x, first) | Vector.Equals(x, second) | Vector.Equals(x, third);
            }
            count += Sum(lanes);
        }
        for (; i < length; i++)
        {
            if (s[i] == a || s[i] == b || s[i] == c) count++;
        }
        return count;
    }

    private static bool CanSplitCounted(StringSplitOptions options) =>
        options == StringSplitOptions.None && Vector.IsHardwareAccelerated && !DictionaryHashing.RuntimeHashes;

    private bool CanSplitNonEmpty(int count, StringSplitOptions options) =>
        count == int.MaxValue && options == StringSplitOptions.RemoveEmptyEntries && _length != 0 && Vector.IsHardwareAccelerated
        && !DictionaryHashing.RuntimeHashes;

    /// <summary>
    /// As <see cref="SplitCounted"/>, without the empty pieces. What is counted is where the others start: at a character that isn't a
    /// separator and follows one, or the start of the text.
    /// </summary>
    private static unsafe Stringlet[] SplitNonEmpty(string text, int start, int length, char a, char b, char c)
    {
        CheckRange(text, start, length);
        fixed (char* p = text)
        {
            char* s = p + start;
            int count = CountNonEmpty(s, length, a, b, c);
            if (count == 0) return Array.Empty<Stringlet>();
            var pieces = new Stringlet[count];
            if (count < length / SplitSearchLength)
            {
                SplitNonEmptyBySearch(text, start, new ReadOnlySpan<char>(s, length), a, b, c, pieces);
                return pieces;
            }
            int from = 0, n = 0;
            for (int i = 0; i < length; i++)
            {
                char x = s[i];
                if (x != a && x != b && x != c) continue;
                if (i != from) pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + 1;
            }
            if (from != length) pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SplitNonEmptyBySearch(string text, int start, ReadOnlySpan<char> rest, char a, char b, char c, Stringlet[] pieces)
    {
        for (int n = 0; n < pieces.Length; n++)
        {
            int from = 0;
            while (rest[from] == a || rest[from] == b || rest[from] == c) from++;
            rest = rest.Slice(from);
            start += from;
            int found = a == b && b == c ? rest.IndexOf(a) : b == c ? rest.IndexOfAny(a, b) : rest.IndexOfAny(a, b, c);
            if (found < 0) found = rest.Length; // only in the last piece
            pieces[n] = CreateUnchecked(text, start, found);
            rest = rest.Slice(found);
            start += found;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int CountNonEmpty(char* s, int length, char a, char b, char c)
    {
        int count = s[0] == a || s[0] == b || s[0] == c ? 0 : 1, i = 1;
        Vector<ushort> first = new(a), second = new(b), third = new(c);
        while (length - i >= Vector<ushort>.Count)
        {
            // Each lane counts down from 0, once per vector at most, so it can't pass 65535.
            int stop = Math.Min(length - i, Vector<ushort>.Count * ushort.MaxValue) + i - Vector<ushort>.Count;
            Vector<ushort> lanes = Vector<ushort>.Zero;
            for (; i <= stop; i += Vector<ushort>.Count)
            {
                Vector<ushort> x = Unsafe.ReadUnaligned<Vector<ushort>>(s + i), before = Unsafe.ReadUnaligned<Vector<ushort>>(s + i - 1);
                lanes -= Vector.AndNot(
                    Vector.Equals(before, first) | Vector.Equals(before, second) | Vector.Equals(before, third),
                    Vector.Equals(x, first) | Vector.Equals(x, second) | Vector.Equals(x, third));
            }
            count += Sum(lanes);
        }
        for (; i < length; i++)
        {
            char x = s[i], before = s[i - 1];
            if ((before == a || before == b || before == c) && x != a && x != b && x != c) count++;
        }
        return count;
    }

    /// <summary>
    /// Splits at one character into at most <paramref name="count"/> pieces, or returns null when that is left to the general
    /// path: text that is empty or, for many pieces, long, a count below 2, and options other than <see cref="StringSplitOptions.RemoveEmptyEntries"/>.
    /// </summary>
    private Stringlet[]? SplitPinned(char separator, int count, StringSplitOptions options)
    {
        // One test, so short text and small counts skip the rest.
        if (_length >= CountedSplitCount && count > PinnedSplitFew)
        {
            if (_length >= NonEmptySplit && _length < NonEmptySplitEnd && CanSplitNonEmpty(count, options)) return SplitNonEmpty(_value!, _start, _length, separator, separator, separator);
            if (CanSplitCounted(options)) return SplitCounted(_value!, _start, _length, separator, separator, separator, count);
        }
        return CanSplitPinned(count, options, PinnedSplitCount)
            ? SplitPinned(_value!, _start, _length, separator, separator, separator, whiteSpace: false, count, options == StringSplitOptions.RemoveEmptyEntries)
            : null;
    }

    /// <summary>As above, at any of up to three characters, or at white-space when there are none.</summary>
    private Stringlet[]? SplitPinned(char[]? separator, int count, StringSplitOptions options)
    {
        bool removeEmpty = options == StringSplitOptions.RemoveEmptyEntries;
        if (separator is null || separator.Length == 0)
        {
            // At any length: the array builder has no vectors for white-space here either.
            return CanSplitPinned(count, options, int.MaxValue)
                ? SplitPinned(_value!, _start, _length, ' ', ' ', ' ', whiteSpace: true, count, removeEmpty)
                : null;
        }
        if (separator.Length == 1) return SplitPinned(separator[0], count, options) ?? SplitLong(separator[0], count, options);
        if (separator.Length > 3) return null;
        char a = separator[0], b = separator[1], c = separator[separator.Length - 1];
        if (CanSplitNonEmpty(count, options)) return SplitNonEmpty(_value!, _start, _length, a, b, c);
        if (_length >= CountedSplitCount && count > PinnedSplitFew && CanSplitCounted(options)) return SplitCounted(_value!, _start, _length, a, b, c, count);
        if (!CanSplitPinned(count, options, PinnedSplitAny)) return null;
        return SplitPinned(_value!, _start, _length, a, b, c, whiteSpace: false, count, removeEmpty);
    }

    private bool CanSplitPinned(int count, StringSplitOptions options, int lengthLimit) =>
        _length != 0 && (_length < lengthLimit || count <= PinnedSplitFew) && count > 1
        && (uint)options <= (uint)StringSplitOptions.RemoveEmptyEntries && !DictionaryHashing.RuntimeHashes;

    private static unsafe Stringlet[] SplitPinned(string text, int start, int length, char a, char b, char c, bool whiteSpace, int count, bool removeEmpty)
    {
        CheckRange(text, start, length);
        fixed (char* p = text)
        {
            // Counted with the same method that fills the array, so the two agree.
            int pieces = FillPieces(text, start, p + start, length, a, b, c, whiteSpace, count, removeEmpty, null);
            if (pieces == 0) return Array.Empty<Stringlet>();
            var result = new Stringlet[pieces];
            FillPieces(text, start, p + start, length, a, b, c, whiteSpace, count, removeEmpty, result);
            return result;
        }
    }

    /// <summary>Returns the number of pieces, and writes them to <paramref name="target"/> when it isn't null. The last one holds the rest of the text.</summary>
    private static unsafe int FillPieces(string text, int start, char* s, int length, char a, char b, char c, bool whiteSpace, int count, bool removeEmpty, Stringlet[]? target)
    {
        int from = 0, n = 0;
        while (n < count - 1)
        {
            int i = whiteSpace ? NextWhiteSpace(s, from, length) : NextSeparator(s, from, length, a, b, c);
            if (i == length) break;
            if (i != from || !removeEmpty)
            {
                if (target is not null) target[n] = CreateUnchecked(text, start + from, i - from);
                n++;
            }
            from = i + 1;
        }
        if (removeEmpty)
        {
            // Empty pieces before the last one are dropped as well.
            while (from < length && (s[from] == a || s[from] == b || s[from] == c || (whiteSpace && IsOtherWhiteSpace(s[from])))) from++;
            if (from == length) return n;
        }
        if (target is not null) target[n] = CreateUnchecked(text, start + from, length - from);
        return n + 1;
    }

    // Methods of their own, so everything the loops use is in registers.

    /// <summary>The next separator at or after <paramref name="i"/>, or <paramref name="length"/>.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int NextSeparator(char* s, int i, int length, char a, char b, char c)
    {
        int stop = length - i > PinnedSplitScan ? i + PinnedSplitScan : length;
        if (a == b && b == c)
        {
            for (; i < stop; i++)
            {
                if (s[i] == a) return i;
            }
        }
        else
        {
            for (; i < stop; i++)
            {
                char x = s[i];
                if (x == a || x == b || x == c) return i;
            }
        }
        if (i == length) return length;
        int found = a == b && b == c ? IndexOfPinned(s, i, length, a) : IndexOfAnyPinned(s, i, length, a, b, c);
        return found < 0 ? length : found;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int NextWhiteSpace(char* s, int i, int length)
    {
        for (; i < length; i++)
        {
            char x = s[i];
            if (x == ' ' || IsOtherWhiteSpace(x)) return i;
        }
        return length;
    }

    /// <summary>White-space but the space. Printable ASCII is answered without a call.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsOtherWhiteSpace(char x) => (uint)(x - '!') > '~' - '!' && char.IsWhiteSpace(x);

    /// <summary>A separator string of at least one character, compared ordinally.</summary>
    private static unsafe Stringlet[] SplitPinned(string text, int start, int length, string separator, int separatorStart, int separatorLength)
    {
        CheckRange(text, start, length);
        CheckRange(separator, separatorStart, separatorLength);
        fixed (char* p = text)
        fixed (char* q = separator)
        {
            char* s = p + start, t = q + separatorStart;
            char first = *t;
            int last = length - separatorLength; // the last position a separator can start at
            int count = 0, from = 0, n = 0;
            for (int i = 0; i <= last; i++)
            {
                if (s[i] != first || !SameChars(s + i, t, separatorLength)) continue;
                count++;
                i += separatorLength - 1;
            }
            var pieces = new Stringlet[count + 1];
            for (int i = 0; n < count; i++)
            {
                if (s[i] != first || !SameChars(s + i, t, separatorLength)) continue;
                pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + separatorLength;
                i = from - 1;
            }
            pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>A separator string of at least one character, compared ordinally, without the empty pieces.</summary>
    private static unsafe Stringlet[] SplitNonEmptyText(string text, int start, int length, string separator, int separatorStart, int separatorLength)
    {
        CheckRange(text, start, length);
        CheckRange(separator, separatorStart, separatorLength);
        fixed (char* p = text)
        fixed (char* q = separator)
        {
            char* s = p + start, t = q + separatorStart;
            char first = *t;
            int last = length - separatorLength; // the last position a separator can start at
            int count = 0, from = 0, n = 0;
            for (int i = 0; i <= last; i++)
            {
                if (s[i] != first || !SameChars(s + i, t, separatorLength)) continue;
                if (i != from) count++;
                from = i + separatorLength;
                i = from - 1;
            }
            if (from != length) count++;
            if (count == 0) return Array.Empty<Stringlet>();
            var pieces = new Stringlet[count];
            from = 0;
            for (int i = 0; i <= last; i++)
            {
                if (s[i] != first || !SameChars(s + i, t, separatorLength)) continue;
                if (i != from) pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + separatorLength;
                i = from - 1;
            }
            if (from != length) pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>
    /// Splits longer text at a pair of characters. They have to differ: then no two pairs overlap, and all that are counted are separators.
    /// </summary>
    private static unsafe Stringlet[] SplitCountedPair(string text, int start, int length, char a, char b)
    {
        CheckRange(text, start, length);
        fixed (char* p = text)
        {
            char* s = p + start;
            int count = CountPairs(s, length, a, b);
            var pieces = new Stringlet[count + 1];
            int from = 0, n = 0;
            if (count < length / PairSearchLength)
            {
                char* pair = stackalloc char[2] { a, b };
                from = SplitBySearch(text, start, new ReadOnlySpan<char>(s, length), new ReadOnlySpan<char>(pair, 2), pieces);
                n = count;
            }
            for (int i = 0; n < count; i++)
            {
                if (s[i] != a || s[i + 1] != b) continue;
                pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + 2;
                i++;
            }
            pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>As <see cref="SplitSearchLength"/>, for a pair.</summary>
    private const int PairSearchLength = 16;

    /// <summary>Writes every piece but the last, and returns where that one starts.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int SplitBySearch(string text, int start, ReadOnlySpan<char> rest, ReadOnlySpan<char> separator, Stringlet[] pieces)
    {
        int from = start;
        for (int n = 0; n < pieces.Length - 1; n++)
        {
            int found = rest.IndexOf(separator);
            pieces[n] = CreateUnchecked(text, from, found);
            rest = rest.Slice(found + separator.Length);
            from += found + separator.Length;
        }
        return from - start;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe int CountPairs(char* s, int length, char a, char b)
    {
        int count = 0, i = 0;
        length--; // where a pair can't start any more
        Vector<ushort> first = new(a), second = new(b);
        while (length - i >= Vector<ushort>.Count)
        {
            // Each lane counts down from 0, once per vector at most, so it can't pass 65535.
            int stop = Math.Min(length - i, Vector<ushort>.Count * ushort.MaxValue) + i - Vector<ushort>.Count;
            Vector<ushort> lanes = Vector<ushort>.Zero;
            for (; i <= stop; i += Vector<ushort>.Count)
            {
                lanes -= Vector.Equals(Unsafe.ReadUnaligned<Vector<ushort>>(s + i), first) & Vector.Equals(Unsafe.ReadUnaligned<Vector<ushort>>(s + i + 1), second);
            }
            count += Sum(lanes);
        }
        for (; i < length; i++)
        {
            if (s[i] == a && s[i + 1] == b) count++;
        }
        return count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Sum(Vector<ushort> lanes)
    {
        Vector.Widen(lanes, out Vector<uint> low, out Vector<uint> high);
        return (int)Vector.Dot(low + high, Vector<uint>.One);
    }

    /// <summary>
    /// Several separator strings, compared ordinally: at each position the first in the array that matches. Null and empty ones
    /// match nothing. The array may change meanwhile, so the second pass is bounded by the text as well as by the count.
    /// </summary>
    private static unsafe Stringlet[] SplitPinned(string text, int start, int length, string?[] separators)
    {
        CheckRange(text, start, length);
        // Bit c % 64 is set for each separator's first character c, so most positions are passed over by one test.
        ulong firsts = 0;
        foreach (string? separator in separators)
        {
            if (separator is { Length: > 0 }) firsts |= 1UL << separator[0];
        }
        fixed (char* p = text)
        {
            char* s = p + start;
            int count = 0, from = 0, n = 0;
            for (int i = 0; i < length; i++)
            {
                if ((firsts >> s[i] & 1) == 0) continue;
                int matched = MatchAny(s + i, length - i, separators);
                if (matched == 0) continue;
                count++;
                i += matched - 1;
            }
            var pieces = new Stringlet[count + 1];
            for (int i = 0; n < count && i < length; i++)
            {
                if ((firsts >> s[i] & 1) == 0) continue;
                int matched = MatchAny(s + i, length - i, separators);
                if (matched == 0) continue;
                pieces[n++] = CreateUnchecked(text, start + from, i - from);
                from = i + matched;
                i = from - 1;
            }
            pieces[n] = CreateUnchecked(text, start + from, length - from);
            return pieces;
        }
    }

    /// <summary>The length of the first separator that the text starts with, or 0.</summary>
    private static unsafe int MatchAny(char* s, int length, string?[] separators)
    {
        foreach (string? separator in separators)
        {
            if (separator is null || separator.Length == 0 || separator[0] != *s || separator.Length > length) continue;
            int k = 1;
            while (k < separator.Length && separator[k] == s[k]) k++;
            if (k == separator.Length) return k;
        }
        return 0;
    }

    /// <summary>Whether two texts of <paramref name="length"/> characters are equal, given that their first characters are.</summary>
    private static unsafe bool SameChars(char* x, char* y, int length)
    {
        for (int i = 1; i < length; i++)
        {
            if (x[i] != y[i]) return false;
        }
        return true;
    }
}
#endif
