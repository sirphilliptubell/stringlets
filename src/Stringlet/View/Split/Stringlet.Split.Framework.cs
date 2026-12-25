#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Split without options on .NET Framework, where searching a portable span costs a call per piece and building the
// enumerable and the position buffer costs more than a short text's whole split. Each method reads the pinned string
// twice: once to count the separators, once to fill an array of exactly the right size. The range is checked against the
// string held in the parameter, so a torn view can't read past it.
public readonly partial struct Stringlet
{
    /// <summary>
    /// Text shorter than this is split here. In longer text with few separators the array builder's <c>IndexOf</c>, which
    /// is vectorized, wins (<c>ATTEMPTS.Framework.md</c>).
    /// </summary>
    private const int PinnedSplit = 72;

    /// <summary>The same for two or three separators without empty pieces.</summary>
    private const int PinnedSplitAny = 128;

    /// <summary>The same for white-space.</summary>
    private const int PinnedSplitWhiteSpace = 256;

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
    /// Splits at one character into at most <paramref name="count"/> pieces, or returns null when that is left to the general
    /// path: text that is empty or, for many pieces, long, a count below 2, and options other than <see cref="StringSplitOptions.RemoveEmptyEntries"/>.
    /// </summary>
    private Stringlet[]? SplitPinned(char separator, int count, StringSplitOptions options) =>
        CanSplitPinned(count, options, PinnedSplit)
            ? SplitPinned(_value!, _start, _length, separator, separator, separator, whiteSpace: false, count, options == StringSplitOptions.RemoveEmptyEntries)
            : null;

    /// <summary>As above, at any of up to three characters, or at white-space when there are none.</summary>
    private Stringlet[]? SplitPinned(char[]? separator, int count, StringSplitOptions options)
    {
        bool removeEmpty = options == StringSplitOptions.RemoveEmptyEntries;
        if (separator is null || separator.Length == 0)
        {
            return CanSplitPinned(count, options, PinnedSplitWhiteSpace)
                ? SplitPinned(_value!, _start, _length, ' ', ' ', ' ', whiteSpace: true, count, removeEmpty)
                : null;
        }
        if (separator.Length > 3 || !CanSplitPinned(count, options, separator.Length == 1 ? PinnedSplit : PinnedSplitAny)) return null;
        return SplitPinned(_value!, _start, _length, separator[0], separator[separator.Length >> 1], separator[separator.Length - 1], whiteSpace: false, count, removeEmpty);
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
