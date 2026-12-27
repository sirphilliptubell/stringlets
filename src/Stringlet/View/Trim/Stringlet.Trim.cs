using System;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Returns a zero-copy view with leading and trailing white-space removed.</summary>
    public Stringlet Trim() => TrimWhiteSpace(true, true);

    /// <summary>Returns a zero-copy view with leading and trailing occurrences of <paramref name="trimChar"/> removed.</summary>
    public Stringlet Trim(char trimChar) => TrimChar(trimChar, true, true);

    /// <summary>Returns a zero-copy view with leading and trailing occurrences of <paramref name="trimChars"/> removed (white-space when null or empty).</summary>
    public Stringlet Trim(params char[]? trimChars) =>
        trimChars is null || trimChars.Length == 0 ? TrimWhiteSpace(true, true) : TrimAny(trimChars, true, true);

    /// <summary>Returns a zero-copy view with leading and trailing occurrences of <paramref name="trimChars"/> removed (white-space when empty).</summary>
    public Stringlet Trim(params ReadOnlySpan<char> trimChars) =>
        trimChars.IsEmpty ? TrimWhiteSpace(true, true) : TrimAny(trimChars, true, true);

    /// <summary>Returns a zero-copy view with leading white-space removed.</summary>
    public Stringlet TrimStart() => TrimWhiteSpace(true, false);

    /// <summary>Returns a zero-copy view with leading occurrences of <paramref name="trimChar"/> removed.</summary>
    public Stringlet TrimStart(char trimChar) => TrimChar(trimChar, true, false);

    /// <summary>Returns a zero-copy view with leading occurrences of <paramref name="trimChars"/> removed (white-space when null or empty).</summary>
    public Stringlet TrimStart(params char[]? trimChars) =>
        trimChars is null || trimChars.Length == 0 ? TrimWhiteSpace(true, false) : TrimAny(trimChars, true, false);

    /// <summary>Returns a zero-copy view with leading occurrences of <paramref name="trimChars"/> removed (white-space when empty).</summary>
    public Stringlet TrimStart(params ReadOnlySpan<char> trimChars) =>
        trimChars.IsEmpty ? TrimWhiteSpace(true, false) : TrimAny(trimChars, true, false);

    /// <summary>Returns a zero-copy view with trailing white-space removed.</summary>
    public Stringlet TrimEnd() => TrimWhiteSpace(false, true);

    /// <summary>Returns a zero-copy view with trailing occurrences of <paramref name="trimChar"/> removed.</summary>
    public Stringlet TrimEnd(char trimChar) => TrimChar(trimChar, false, true);

    /// <summary>Returns a zero-copy view with trailing occurrences of <paramref name="trimChars"/> removed (white-space when null or empty).</summary>
    public Stringlet TrimEnd(params char[]? trimChars) =>
        trimChars is null || trimChars.Length == 0 ? TrimWhiteSpace(false, true) : TrimAny(trimChars, false, true);

    /// <summary>Returns a zero-copy view with trailing occurrences of <paramref name="trimChars"/> removed (white-space when empty).</summary>
    public Stringlet TrimEnd(params ReadOnlySpan<char> trimChars) =>
        trimChars.IsEmpty ? TrimWhiteSpace(false, true) : TrimAny(trimChars, false, true);

    private Stringlet TrimWhiteSpace(bool head, bool tail)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        if (!DictionaryHashing.RuntimeHashes && _value is not null)
        {
            string value = _value;
            int first = _start, last = _start + _length - 1;
            // Most views have nothing to trim: answer with two reads.
            if (_length == 0 || ((!head || !char.IsWhiteSpace(value[first])) && (!tail || !char.IsWhiteSpace(value[last])))) return this;
            if (head)
            {
                while (first <= last && char.IsWhiteSpace(value[first])) first++;
            }
            if (tail)
            {
                while (last >= first && char.IsWhiteSpace(value[last])) last--;
            }
            return SliceUnchecked(first - _start, last - first + 1);
        }
#endif
        ReadOnlySpan<char> span = AsSpan();
        int start = 0;
        int end = span.Length - 1;
        if (head)
        {
            while (start < span.Length && char.IsWhiteSpace(span[start])) start++;
        }
        if (tail)
        {
            while (end >= start && char.IsWhiteSpace(span[end])) end--;
        }
        return SliceUnchecked(start, end - start + 1);
    }

    private Stringlet TrimChar(char trimChar, bool head, bool tail)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        if (!DictionaryHashing.RuntimeHashes && _value is not null)
        {
            string value = _value;
            int first = _start, last = _start + _length - 1;
            if (head)
            {
                while (first <= last && value[first] == trimChar) first++;
            }
            if (tail)
            {
                while (last >= first && value[last] == trimChar) last--;
            }
            return SliceUnchecked(first - _start, last - first + 1);
        }
#endif
        ReadOnlySpan<char> span = AsSpan();
        int start = 0;
        int end = span.Length - 1;
        if (head)
        {
            while (start < span.Length && span[start] == trimChar) start++;
        }
        if (tail)
        {
            while (end >= start && span[end] == trimChar) end--;
        }
        return SliceUnchecked(start, end - start + 1);
    }

#if !NET6_0_OR_GREATER
    /// <summary>With more characters than this to trim, searching them as a span is faster than <see cref="IsOneOf"/>.</summary>
    private const int TrimLoopCharacters = 10;

    /// <summary>
    /// The overload that arrays bind to. On .NET Framework a loop over a short array costs less than a search of a portable
    /// span for each character of the text.
    /// </summary>
    private Stringlet TrimAny(char[] trimChars, bool head, bool tail)
    {
        if (DictionaryHashing.RuntimeHashes || _value is null || trimChars.Length > TrimLoopCharacters) return TrimAny(trimChars.AsSpan(), head, tail);
        string value = _value;
        int first = _start, last = _start + _length - 1;
        if (head)
        {
            while (first <= last && IsOneOf(trimChars, value[first])) first++;
        }
        if (tail)
        {
            while (last >= first && IsOneOf(trimChars, value[last])) last--;
        }
        return SliceUnchecked(first - _start, last - first + 1);
    }

    private static bool IsOneOf(char[] chars, char c)
    {
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == c) return true;
        }
        return false;
    }
#elif NET8_0_OR_GREATER
    /// <summary>With more characters than this to trim, searching them as a span is faster than <see cref="IsOneOf"/>.</summary>
    private const int TrimLoopCharacters = 12;

    private static bool IsOneOf(ReadOnlySpan<char> chars, char c)
    {
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == c) return true;
        }
        return false;
    }
#endif

    private Stringlet TrimAny(ReadOnlySpan<char> trimChars, bool head, bool tail)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        if (!DictionaryHashing.RuntimeHashes && _value is not null)
        {
            string value = _value;
            int first = _start, last = _start + _length - 1;
            if (head)
            {
                while (first <= last && trimChars.IndexOf(value[first]) >= 0) first++;
            }
            if (tail)
            {
                while (last >= first && trimChars.IndexOf(value[last]) >= 0) last--;
            }
            return SliceUnchecked(first - _start, last - first + 1);
        }
#endif
        ReadOnlySpan<char> span = AsSpan();
        int start = 0;
        int end = span.Length - 1;
#if NET8_0_OR_GREATER
        if (trimChars.Length <= TrimLoopCharacters)
        {
            if (head)
            {
                while (start < span.Length && IsOneOf(trimChars, span[start])) start++;
            }
            if (tail)
            {
                while (end >= start && IsOneOf(trimChars, span[end])) end--;
            }
            return SliceUnchecked(start, end - start + 1);
        }
#endif
        if (head)
        {
            while (start < span.Length && trimChars.IndexOf(span[start]) >= 0) start++;
        }
        if (tail)
        {
            while (end >= start && trimChars.IndexOf(span[end]) >= 0) end--;
        }
        return SliceUnchecked(start, end - start + 1);
    }

#if NETCOREAPP3_0_OR_GREATER
    /// <summary>Removes all leading and trailing occurrences of <paramref name="trimRune"/> (zero-copy).</summary>
    public Stringlet Trim(Rune trimRune)
    {
        if (trimRune.IsBmp) return Trim((char)trimRune.Value);
        Span<char> pair = stackalloc char[2];
        trimRune.EncodeToUtf16(pair);
        ReadOnlySpan<char> s = AsSpan();
        int index = 0;
        while ((uint)(index + 1) < (uint)s.Length && s[index] == pair[0] && s[index + 1] == pair[1]) index += 2;
        int endIndex = s.Length - 2;
        while (endIndex > index && s[endIndex] == pair[0] && s[endIndex + 1] == pair[1]) endIndex -= 2;
        return SliceUnchecked(index, endIndex + 2 - index);
    }

    /// <summary>Removes all leading occurrences of <paramref name="trimRune"/> (zero-copy).</summary>
    public Stringlet TrimStart(Rune trimRune)
    {
        if (trimRune.IsBmp) return TrimStart((char)trimRune.Value);
        Span<char> pair = stackalloc char[2];
        trimRune.EncodeToUtf16(pair);
        ReadOnlySpan<char> s = AsSpan();
        int index = 0;
        while ((uint)(index + 1) < (uint)s.Length && s[index] == pair[0] && s[index + 1] == pair[1]) index += 2;
        return SliceUnchecked(index, s.Length - index);
    }

    /// <summary>Removes all trailing occurrences of <paramref name="trimRune"/> (zero-copy).</summary>
    public Stringlet TrimEnd(Rune trimRune)
    {
        if (trimRune.IsBmp) return TrimEnd((char)trimRune.Value);
        Span<char> pair = stackalloc char[2];
        trimRune.EncodeToUtf16(pair);
        ReadOnlySpan<char> s = AsSpan();
        int endIndex = s.Length - 2;
        while ((uint)endIndex < (uint)s.Length && s[endIndex] == pair[0] && s[endIndex + 1] == pair[1]) endIndex -= 2;
        return SliceUnchecked(0, endIndex + 2);
    }
#endif
}
