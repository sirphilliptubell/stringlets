#if NET8_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    private Stringlet[] SplitString(Stringlet separator)
    {
        Stringlet self = this; // one copy: the searched text and the returned piece are the same view, even if torn
        if (self._length != 0 && self._length < StringNoSeparatorCheck && separator._length != 0
            && self.AsSpan().IndexOf(separator.AsSpan()) < 0)
        {
            return [self];
        }
        return ToArray(EnumerateSplit(separator, int.MaxValue, StringSplitOptions.None));
    }

    /// <summary>
    /// Splits at several separator strings, compared ordinally: at each position the first in the array that matches. Null and
    /// empty ones match nothing. This view isn't empty.
    /// </summary>
    private Stringlet[] SplitStrings(string?[] separators)
    {
        Stringlet self = this; // one copy: the searched text and the pieces are the same view, even if torn
        ReadOnlySpan<char> text = self.AsSpan();
        // Bit c % 64 is set for each separator's first character c, so most positions are passed over by one test.
        ulong firsts = 0;
        foreach (string? separator in separators)
        {
            if (!string.IsNullOrEmpty(separator)) firsts |= 1UL << separator[0];
        }

        // Where each separator starts and ends, one after the other.
        var ends = new SplitArray.PositionBuffer(stackalloc int[Math.Min(text.Length + 1, SeveralStringsStack) * 2]);
        try
        {
            for (int i = 0; i < text.Length; i++)
            {
                if ((firsts >> text[i] & 1) == 0) continue;
                int matched = MatchAny(text.Slice(i), separators);
                if (matched == 0) continue;
                ends.Add(i);
                i += matched;
                ends.Add(i);
                i--;
            }
            ReadOnlySpan<int> found = ends.AsSpan();
            if (found.Length == 0) return [self];
            var pieces = new Stringlet[found.Length / 2 + 1];
            int from = 0;
            for (int n = 0; n < pieces.Length - 1; n++)
            {
                pieces[n] = self.SliceUnchecked(from, found[2 * n] - from);
                from = found[2 * n + 1];
            }
            pieces[^1] = self.SliceUnchecked(from);
            return pieces;
        }
        finally
        {
            ends.Dispose();
        }
    }

    /// <summary>How many separators <see cref="SplitStrings"/> has room for on the stack.</summary>
    private const int SeveralStringsStack = 64;

    /// <summary>The length of the first separator that the text starts with, or 0.</summary>
    private static int MatchAny(ReadOnlySpan<char> text, string?[] separators)
    {
        foreach (string? separator in separators)
        {
            if (string.IsNullOrEmpty(separator) || separator[0] != text[0] || separator.Length > text.Length) continue;
            int k = 1;
            while (k < separator.Length && separator[k] == text[k]) k++;
            if (k == separator.Length) return k;
        }
        return 0;
    }
}
#endif
