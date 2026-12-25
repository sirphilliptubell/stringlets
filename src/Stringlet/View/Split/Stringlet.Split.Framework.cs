#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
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

    private static void CheckRange(string text, int start, int length)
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
