using System;
using System.Globalization;
using System.Runtime.CompilerServices;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

// The backward searches. The header of Stringlet.IndexOf.cs says what they mirror, and what they allocate and when. Here,
// every char overload that takes a comparison came with .NET 11.
public readonly partial struct Stringlet
{
    #region LastIndexOf (char)

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/>, or -1 (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int LastIndexOf(char value)
    {
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length >= DictionaryHashing.CharSearchCutoff) return LastIndexOfSpan(value);
            if (_length == 0) return -1;
            int found = _value!.LastIndexOf(value, _start + _length - 1, _length);
            return found < 0 ? -1 : found - _start;
        }
#endif
        return AsSpan().LastIndexOf(value);
    }

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/>, or -1 (ordinal).</summary>
    public int LastIndexOf(char value, int startIndex) => LastIndexOf(value, startIndex, startIndex + 1);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters, or -1.</summary>
    public int LastIndexOf(char value, int startIndex, int count)
    {
        if (_length == 0) return -1;
        if ((uint)startIndex >= (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)startIndex + 1) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        int startSearchAt = startIndex + 1 - count;
#if NET6_0_OR_GREATER
        int result = _value!.AsSpan(_start + startSearchAt, count).LastIndexOf(value);
#else
        // .NET Framework: the range as a view, whose search reads the string and not a portable span.
        int result = SliceUnchecked(startSearchAt, count).LastIndexOf(value);
#endif
        return result < 0 ? result : result + startSearchAt;
    }

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(char value, StringComparison comparisonType) => LastIndexOf(value, _length - 1, comparisonType);

#if NET6_0_OR_GREATER
    /// <summary>
    /// The last occurrence of a value that isn't empty, ignoring case. The runtime compares at every position; this compares only
    /// where the value's first character stands, in either case, and leaves the rest to the runtime when it stands almost everywhere.
    /// </summary>
    private static int LastIndexOfIgnoreCase(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        char first = value[0];
        // Ignoring case, an ASCII letter equals only its two forms.
        if (first < 0x80 && value.Length <= text.Length)
        {
            char other = IsAsciiLetter(first) ? (char)(first ^ 0x20) : first;
            int starts = text.Length - value.Length + 1, credit = MissCredit;
            while (true)
            {
                int at = text.Slice(0, starts).LastIndexOfAny(first, other);
                if (at < 0) return -1;
                if (text.Slice(at, value.Length).Equals(value, StringComparison.OrdinalIgnoreCase)) return at;
                credit += starts - at - MissCost;
                starts = at;
                if (starts == 0) return -1;
                if (credit < 0) break;
            }
            text = text.Slice(0, starts - 1 + value.Length);
        }
        return text.LastIndexOf(value, StringComparison.OrdinalIgnoreCase);
    }

    // A comparison that fails costs about as much as the runtime takes for this many positions, and some are always allowed.
    private const int MissCost = 6, MissCredit = 12;
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(char value, int startIndex, StringComparison comparisonType) => LastIndexOf(value, startIndex, startIndex + 1, comparisonType);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(char value, int startIndex, int count, StringComparison comparisonType)
    {
        if (_length == 0) return -1;
        switch (comparisonType)
        {
            case StringComparison.CurrentCulture:
            case StringComparison.CurrentCultureIgnoreCase:
                return CultureLastIndexOfChar(CultureInfo.CurrentCulture.CompareInfo, value, startIndex, count, CaseOptions(comparisonType));
            case StringComparison.InvariantCulture:
            case StringComparison.InvariantCultureIgnoreCase:
                return CultureLastIndexOfChar(CultureInfo.InvariantCulture.CompareInfo, value, startIndex, count, CaseOptions(comparisonType));
            case StringComparison.Ordinal:
                return LastIndexOf(value, startIndex, count);
            case StringComparison.OrdinalIgnoreCase:
                int startSearchAt = startIndex + 1 - count;
                if (startIndex < 0 || startIndex >= _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
                if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
                if (startSearchAt < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startSearchAt));
                int index = LastIndexOfCharOrdinalIgnoreCase(AsSpan(startSearchAt, count), value);
                return index < 0 ? index : startSearchAt + index;
            default:
                ThrowHelper.ThrowStringComparison();
                return -1;
        }
    }

    #endregion

    #region LastIndexOfAny

    /// <summary>Returns the index of the last occurrence of any character in <paramref name="anyOf"/>, or -1 (ordinal).</summary>
    public int LastIndexOfAny(char[] anyOf)
    {
        if (anyOf is null) ThrowHelper.ThrowArgumentNull(nameof(anyOf));
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length == 0) return -1;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
            if ((uint)(anyOf.Length - 1) <= 2) return FindLastPinned(anyOf[0], anyOf[anyOf.Length >> 1], anyOf[anyOf.Length - 1]);
#endif
            if (DictionaryHashing.SpanSearchesLastAnyFaster(_length, anyOf.Length)) return LastIndexOfAnySpan(anyOf);
            int found = _value!.LastIndexOfAny(anyOf, _start + _length - 1, _length);
            return found < 0 ? -1 : found - _start;
        }
#endif
        return SearchHelpers.LastIndexOfAny(AsSpan(), anyOf);
    }

    /// <summary>Returns the index of the last occurrence of any character in <paramref name="anyOf"/> at or before <paramref name="startIndex"/>, or -1.</summary>
    public int LastIndexOfAny(char[] anyOf, int startIndex) => LastIndexOfAny(anyOf, startIndex, startIndex + 1);

    /// <summary>Returns the index of the last occurrence of any character in <paramref name="anyOf"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters, or -1.</summary>
    public int LastIndexOfAny(char[] anyOf, int startIndex, int count)
    {
        if (anyOf is null) ThrowHelper.ThrowArgumentNull(nameof(anyOf));
        if (_length == 0) return -1;
        if ((uint)startIndex >= (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (count < 0 || count - 1 > startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        int startSearchAt = startIndex + 1 - count;
#if NET6_0_OR_GREATER
        int result = SearchHelpers.LastIndexOfAny(_value!.AsSpan(_start + startSearchAt, count), anyOf);
#else
        // .NET Framework: the range as a view, whose search reads the string and not a portable span.
        int result = SliceUnchecked(startSearchAt, count).LastIndexOfAny(anyOf);
#endif
        return result < 0 ? result : result + startSearchAt;
    }

    #endregion

    #region LastIndexOf (string)

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using culture-sensitive rules, like <see cref="string.LastIndexOf(string)"/>.</summary>
#if NET6_0_OR_GREATER
    public int LastIndexOf(Stringlet value) =>
        LastIndexOf(value, _length - 1, _length, StringComparison.CurrentCulture);
#else
    public int LastIndexOf(Stringlet value) =>
        TryLastIndexOfInPlace(value, _length - 1, _length, StringComparison.CurrentCulture, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> (culture-sensitive).</summary>
#if NET6_0_OR_GREATER
    public int LastIndexOf(Stringlet value, int startIndex) =>
        LastIndexOf(value, startIndex, startIndex + 1, StringComparison.CurrentCulture);
#else
    public int LastIndexOf(Stringlet value, int startIndex) =>
        TryLastIndexOfInPlace(value, startIndex, startIndex + 1, StringComparison.CurrentCulture, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!, startIndex); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters (culture-sensitive).</summary>
#if NET6_0_OR_GREATER
    public int LastIndexOf(Stringlet value, int startIndex, int count) =>
        LastIndexOf(value, startIndex, count, StringComparison.CurrentCulture);
#else
    public int LastIndexOf(Stringlet value, int startIndex, int count) =>
        TryLastIndexOfInPlace(value, startIndex, count, StringComparison.CurrentCulture, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!, startIndex, count); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
#if NET6_0_OR_GREATER
    public int LastIndexOf(Stringlet value, StringComparison comparisonType) =>
        // Ordinal or ignoring case, over the whole non-empty view for a non-empty value: the span search itself, without going through
        // CompareInfo (the empty cases keep string's fix-ups below).
        comparisonType == StringComparison.Ordinal && value._length != 0 && _length != 0
            ? AsSpan().LastIndexOf(value.AsSpan())
            : comparisonType == StringComparison.OrdinalIgnoreCase && value._length != 0 && _length != 0
                ? LastIndexOfIgnoreCase(AsSpan(), value.AsSpan())
                : LastIndexOf(value, _length - 1, _length, comparisonType);
#else
    public int LastIndexOf(Stringlet value, StringComparison comparisonType) =>
        TryLastIndexOfInPlace(value, _length - 1, _length, comparisonType, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!, comparisonType); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
#if NET6_0_OR_GREATER
    public int LastIndexOf(Stringlet value, int startIndex, StringComparison comparisonType) =>
        LastIndexOf(value, startIndex, startIndex + 1, comparisonType);
#else
    public int LastIndexOf(Stringlet value, int startIndex, StringComparison comparisonType) =>
        TryLastIndexOfInPlace(value, startIndex, startIndex + 1, comparisonType, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!, startIndex, comparisonType); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(Stringlet value, int startIndex, int count, StringComparison comparisonType)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework and .NET Core differ in LastIndexOf's argument validation order, fix-ups and empty-value results;
        // outside the plainly valid arguments TryLastIndexOfInPlace takes, defer to the running runtime.
        return TryLastIndexOfInPlace(value, startIndex, count, comparisonType, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!, startIndex, count, comparisonType);
#else
        if ((uint)comparisonType > (uint)StringComparison.OrdinalIgnoreCase)
        {
            if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
            ThrowHelper.ThrowStringComparison();
        }
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));

        // Mirrors CompareInfo.LastIndexOf(string, string, int, int, CompareOptions), including its compat fix-ups.
    TryAgain:
        if ((uint)startIndex >= (uint)_length)
        {
            if (startIndex == -1 && _length == 0)
            {
                count = 0;
            }
            else if (startIndex == _length)
            {
                startIndex--;
                if (count > 0) count--;
                goto TryAgain;
            }
            else
            {
                ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
            }
        }

        startIndex = startIndex - count + 1;
        if (!InRange(_length, startIndex, count)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));

        ReadOnlySpan<char> source = AsSpan().Slice(startIndex, count);
        if (comparisonType == StringComparison.OrdinalIgnoreCase && count != 0 && value._length != 0)
        {
            int found = LastIndexOfIgnoreCase(source, value.AsSpan());
            return found >= 0 ? found + startIndex : found;
        }
        CompareOptions options = comparisonType switch
        {
            StringComparison.CurrentCulture => CompareOptions.None,
            StringComparison.CurrentCultureIgnoreCase => CompareOptions.IgnoreCase,
            StringComparison.InvariantCulture => CompareOptions.None,
            StringComparison.InvariantCultureIgnoreCase => CompareOptions.IgnoreCase,
            StringComparison.OrdinalIgnoreCase => CompareOptions.OrdinalIgnoreCase,
            _ => CompareOptions.Ordinal,
        };
        CompareInfo ci = comparisonType is StringComparison.CurrentCulture or StringComparison.CurrentCultureIgnoreCase
            ? CultureInfo.CurrentCulture.CompareInfo
            : CultureInfo.InvariantCulture.CompareInfo;
        int result = ci.LastIndexOf(source, value.AsSpan(), options);
        return result >= 0 ? result + startIndex : result;
#endif
    }

    #endregion

#if NETCOREAPP3_0_OR_GREATER
    #region Rune

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> (ordinal).</summary>
    public int LastIndexOf(Rune value) => LastIndexOf(value, StringComparison.Ordinal);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> (ordinal).</summary>
    public int LastIndexOf(Rune value, int startIndex) => LastIndexOf(value, startIndex, StringComparison.Ordinal);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters (ordinal).</summary>
    public int LastIndexOf(Rune value, int startIndex, int count) => LastIndexOf(value, startIndex, count, StringComparison.Ordinal);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(Rune value, StringComparison comparisonType) => LastIndexOf(value, _length - 1, comparisonType);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(Rune value, int startIndex, StringComparison comparisonType) => LastIndexOf(value, startIndex, startIndex + 1, comparisonType);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(Rune value, int startIndex, int count, StringComparison comparisonType)
    {
        if (_length == 0) return -1;
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if (startIndex - count + 1 < 0) ThrowHelper.ThrowArgumentOutOfRange("startIndex - count + 1");
        if (startIndex >= _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        Span<char> buffer = stackalloc char[2];
        ReadOnlySpan<char> valueChars = buffer.Slice(0, value.EncodeToUtf16(buffer));
        int from = startIndex - count + 1;
        int index = AsSpan(from, count).LastIndexOf(valueChars, comparisonType);
        return index < 0 ? index : from + index;
    }

    #endregion
#endif

    #region Helpers

    // Mirrors CompareInfo.LastIndexOf(string, char, int, int, CompareOptions), including its compat fix-ups.
    private int CultureLastIndexOfChar(CompareInfo ci, char value, int startIndex, int count, CompareOptions options)
    {
    TryAgain:
        if ((uint)startIndex >= (uint)_length)
        {
            if (startIndex == -1 && _length == 0)
            {
                count = 0;
            }
            else if (startIndex == _length)
            {
                startIndex--;
                if (count > 0) count--;
                goto TryAgain;
            }
            else
            {
                ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
            }
        }

        startIndex = startIndex - count + 1;
        if (!InRange(_length, startIndex, count)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
#if NET6_0_OR_GREATER
        ReadOnlySpan<char> valueChars = stackalloc char[1] { value };
        int result = ci.LastIndexOf(AsSpan(startIndex, count), valueChars, options);
#else
        if (count == 0) return -1;
        int result = ci.LastIndexOf(_value!, value, _start + startIndex + count - 1, count, options);
        if (result >= 0) result -= _start + startIndex;
#endif
        return result >= 0 ? result + startIndex : result;
    }

    private static int LastIndexOfCharOrdinalIgnoreCase(ReadOnlySpan<char> source, char value)
    {
        if (value < 0x80)
        {
            char lower = (char)(value | 0x20);
            return IsAsciiLetter(value) ? source.LastIndexOfAny(lower, (char)(value & ~0x20)) : source.LastIndexOf(value);
        }
#if NET11_0_OR_GREATER
        ReadOnlySpan<char> valueChars = stackalloc char[1] { value };
        return source.LastIndexOf(valueChars, StringComparison.OrdinalIgnoreCase);
#else
        char upper = OrdinalCasing.ToUpper(value);
        for (int i = source.Length - 1; i >= 0; i--)
        {
            if (OrdinalCasing.ToUpper(source[i]) == upper) return i;
        }
        return -1;
#endif
    }

    #endregion
}
