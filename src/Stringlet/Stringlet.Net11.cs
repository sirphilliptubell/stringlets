using System;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

// Members added to System.String in .NET 11, ported to every target where their parameter types exist
// (Rune overloads need System.Text.Rune, so they exist on net6.0 and later). Semantics follow the .NET 11 source.
public readonly partial struct Stringlet
{
    #region char + StringComparison

    /// <summary>Determines whether this view starts with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool StartsWith(char value, StringComparison comparisonType)
    {
        ReadOnlySpan<char> valueChars = stackalloc char[1] { value };
        return AsSpan().StartsWith(valueChars, comparisonType);
    }

    /// <summary>Determines whether this view ends with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool EndsWith(char value, StringComparison comparisonType)
    {
        ReadOnlySpan<char> valueChars = stackalloc char[1] { value };
        return AsSpan().EndsWith(valueChars, comparisonType);
    }

    #endregion

#if NETCOREAPP3_0_OR_GREATER
    #region Rune overloads

    /// <summary>Determines whether this view starts with <paramref name="value"/> (ordinal).</summary>
    public bool StartsWith(Rune value)
    {
        if (value.IsBmp) return StartsWith((char)value.Value);
        Span<char> pair = stackalloc char[2];
        value.EncodeToUtf16(pair);
        return _length > 1 && _value![_start] == pair[0] && _value[_start + 1] == pair[1];
    }

    /// <summary>Determines whether this view starts with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool StartsWith(Rune value, StringComparison comparisonType)
    {
        Span<char> buffer = stackalloc char[2];
        return AsSpan().StartsWith(buffer.Slice(0, value.EncodeToUtf16(buffer)), comparisonType);
    }

    /// <summary>Determines whether this view ends with <paramref name="value"/> (ordinal).</summary>
    public bool EndsWith(Rune value)
    {
        if (value.IsBmp) return EndsWith((char)value.Value);
        Span<char> pair = stackalloc char[2];
        value.EncodeToUtf16(pair);
        int end = _start + _length;
        return _length > 1 && _value![end - 2] == pair[0] && _value[end - 1] == pair[1];
    }

    /// <summary>Determines whether this view ends with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool EndsWith(Rune value, StringComparison comparisonType)
    {
        Span<char> buffer = stackalloc char[2];
        return AsSpan().EndsWith(buffer.Slice(0, value.EncodeToUtf16(buffer)), comparisonType);
    }

    /// <summary>Splits this view at each occurrence of <paramref name="separator"/>; the pieces share this view's source.</summary>
    public Stringlet[] Split(Rune separator, StringSplitOptions options = StringSplitOptions.None) => Split(separator, int.MaxValue, options);

    /// <summary>Splits this view into at most <paramref name="count"/> pieces at each occurrence of <paramref name="separator"/>.</summary>
    public Stringlet[] Split(Rune separator, int count, StringSplitOptions options = StringSplitOptions.None) =>
        separator.IsBmp
            ? Split((char)separator.Value, count, options)
            : Split(new Stringlet(separator.ToString()), count, options);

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

    #endregion
#endif
}
