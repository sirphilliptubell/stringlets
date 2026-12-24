using System;
using System.Globalization;
using System.Runtime.CompilerServices;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

// StartsWith and EndsWith. Each mirrors the corresponding System.String member (as of .NET 10): same overloads, same
// defaults (culture-sensitive where string is), same argument validation.
// On netstandard2.0, culture-sensitive work on a partial view materializes a string so results match the running
// runtime's string implementation exactly. OrdinalIgnoreCase work is done in place when the text it needs is ASCII, on
// which every runtime agrees (Internal/AsciiIgnoreCase), and materializes otherwise. Ordinal work never allocates.
// The overloads for a char with a comparison and for a Rune were added to System.String in .NET 11 and follow its
// source. They are on every target where their parameter types exist (Rune: net6.0 and later).
public readonly partial struct Stringlet
{
    /// <summary>Determines whether this view starts with <paramref name="value"/> using culture-sensitive rules, like <see cref="string.StartsWith(string)"/>.</summary>
    public bool StartsWith(Stringlet value) => StartsWith(value, StringComparison.CurrentCulture);

    /// <summary>Determines whether this view starts with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool StartsWith(Stringlet value, StringComparison comparisonType)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes && value._value is not null)
        {
            if (comparisonType == StringComparison.Ordinal) return value._length <= _length && RangeEquals(0, value);
            if (comparisonType == StringComparison.OrdinalIgnoreCase) return value._length <= _length && RangeEqualsIgnoreCase(0, value);
        }
#elif !NET6_0_OR_GREATER
        // .NET Framework, short ordinal prefixes: string's own comparison over the ranges, in a method small enough to
        // stay fast (change perf-parity-round-1); everything else goes to StartsWithCore.
        if (comparisonType == StringComparison.Ordinal && !DictionaryHashing.RuntimeHashes && value._value is not null && value._length < DictionaryHashing.CompareCutoff)
        {
            return value._length <= _length
                && (value._length == 0 || string.CompareOrdinal(_value, _start, value._value, value._start, value._length) == 0);
        }
#endif
        return StartsWithCore(value, comparisonType);
    }

    private bool StartsWithCore(Stringlet value, StringComparison comparisonType)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if (value._length == 0 || SameView(value))
        {
            CheckStringComparison(comparisonType);
            return true;
        }
        switch (comparisonType)
        {
            case StringComparison.Ordinal:
                return AsSpan().StartsWith(value.AsSpan());
#if NET6_0_OR_GREATER
            default:
                return AsSpan().StartsWith(value.AsSpan(), comparisonType);
#else
            case StringComparison.OrdinalIgnoreCase:
                if (value._length > _length) return false;
                if (AsciiIgnoreCase.TryEquals(AsSpan(0, value._length), value.AsSpan(), out bool starts)) return starts;
                return ToString().StartsWith(value.ToString(), comparisonType);
            default:
                return ToString().StartsWith(value.ToString(), comparisonType);
#endif
        }
    }

    /// <summary>Determines whether this view starts with <paramref name="value"/> using the given culture and case rules.</summary>
    public bool StartsWith(Stringlet value, bool ignoreCase, CultureInfo? culture)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if (SameView(value)) return true;
        CompareInfo ci = (culture ?? CultureInfo.CurrentCulture).CompareInfo;
        CompareOptions options = ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None;
#if NET6_0_OR_GREATER
        return ci.IsPrefix(AsSpan(), value.AsSpan(), options);
#else
        return ci.IsPrefix(ToString(), value.ToString(), options);
#endif
    }

    /// <summary>Determines whether this view starts with <paramref name="value"/> (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool StartsWith(char value) => _length != 0 && _value![_start] == value;

    /// <summary>Determines whether this view ends with <paramref name="value"/> using culture-sensitive rules, like <see cref="string.EndsWith(string)"/>.</summary>
    public bool EndsWith(Stringlet value) => EndsWith(value, StringComparison.CurrentCulture);

    /// <summary>Determines whether this view ends with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool EndsWith(Stringlet value, StringComparison comparisonType)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes && value._value is not null)
        {
            if (comparisonType == StringComparison.Ordinal) return value._length <= _length && RangeEquals(_length - value._length, value);
            if (comparisonType == StringComparison.OrdinalIgnoreCase) return value._length <= _length && RangeEqualsIgnoreCase(_length - value._length, value);
        }
#elif !NET6_0_OR_GREATER
        if (comparisonType == StringComparison.Ordinal && !DictionaryHashing.RuntimeHashes && value._value is not null && value._length < DictionaryHashing.CompareCutoff)
        {
            return value._length <= _length
                && (value._length == 0 || string.CompareOrdinal(_value, _start + _length - value._length, value._value, value._start, value._length) == 0);
        }
#endif
        return EndsWithCore(value, comparisonType);
    }

    private bool EndsWithCore(Stringlet value, StringComparison comparisonType)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if (value._length == 0 || SameView(value))
        {
            CheckStringComparison(comparisonType);
            return true;
        }
        switch (comparisonType)
        {
            case StringComparison.Ordinal:
                return AsSpan().EndsWith(value.AsSpan());
#if NET6_0_OR_GREATER
            default:
                return AsSpan().EndsWith(value.AsSpan(), comparisonType);
#else
            case StringComparison.OrdinalIgnoreCase:
                if (value._length > _length) return false;
                if (AsciiIgnoreCase.TryEquals(AsSpan(_length - value._length), value.AsSpan(), out bool ends)) return ends;
                return ToString().EndsWith(value.ToString(), comparisonType);
            default:
                return ToString().EndsWith(value.ToString(), comparisonType);
#endif
        }
    }

    /// <summary>Determines whether this view ends with <paramref name="value"/> using the given culture and case rules.</summary>
    public bool EndsWith(Stringlet value, bool ignoreCase, CultureInfo? culture)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if (SameView(value)) return true;
        CompareInfo ci = (culture ?? CultureInfo.CurrentCulture).CompareInfo;
        CompareOptions options = ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None;
#if NET6_0_OR_GREATER
        return ci.IsSuffix(AsSpan(), value.AsSpan(), options);
#else
        return ci.IsSuffix(ToString(), value.ToString(), options);
#endif
    }

    /// <summary>Determines whether this view ends with <paramref name="value"/> (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool EndsWith(char value) => _length != 0 && _value![_start + _length - 1] == value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool SameView(Stringlet other) =>
        ReferenceEquals(_value, other._value) && _start == other._start && _length == other._length;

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

#if NETCOREAPP3_0_OR_GREATER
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
#endif
}
