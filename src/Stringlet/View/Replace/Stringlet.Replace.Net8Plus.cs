#if NET8_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Up to this length, one character is replaced character by character,</summary>
    private const int ShortReplaceChar = 12;

    /// <summary>if the replacement isn't longer than this.</summary>
    private const int ShortReplacement = 2;

    /// <summary>Counts the matches, then writes the result, without a buffer for their positions. There is at least one.</summary>
    private static Stringlet ReplaceCharShort(ReadOnlySpan<char> src, char oldChar, ReadOnlySpan<char> newValue)
    {
        int count = 0;
        foreach (char c in src)
        {
            if (c == oldChar) count++;
        }
        int newLength = src.Length + (newValue.Length - 1) * count;
        if (newLength == 0) return new Stringlet(string.Empty);
        string result = StringFactory.AllocateForFill(newLength, out Span<char> dest);
        int n = 0;
        foreach (char c in src)
        {
            if (c != oldChar)
            {
                dest[n++] = c;
            }
            else
            {
                foreach (char r in newValue) dest[n++] = r;
            }
        }
        return new Stringlet(result);
    }
}
#endif
