using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    #region Ordering

    /// <summary>Compares this view with <paramref name="strB"/> using culture-sensitive rules, like <see cref="string.CompareTo(string)"/>.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)] // a call copies both views
#endif
#if NET6_0_OR_GREATER
    public int CompareTo(Stringlet strB) => Compare(this, strB, StringComparison.CurrentCulture);
#else
    public int CompareTo(Stringlet strB) => CompareRanges(this, strB, StringComparison.CurrentCulture);
#endif

    /// <summary>Compares this view with a <see cref="Stringlet"/> or <see cref="string"/>, like <see cref="string.CompareTo(object)"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="value"/> is not a <see cref="Stringlet"/> or <see cref="string"/>.</exception>
    public int CompareTo(object? value) => value switch
    {
        null => 1,
        Stringlet s => CompareTo(s),
        string str => CompareTo(new Stringlet(str)),
        _ => throw new ArgumentException("Object must be of type String or Stringlet.", nameof(value)),
    };

    /// <summary>Compares two views using culture-sensitive rules.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)] // a call copies both views
#endif
#if NET6_0_OR_GREATER
    public static int Compare(Stringlet strA, Stringlet strB) => Compare(strA, strB, StringComparison.CurrentCulture);
#else
    public static int Compare(Stringlet strA, Stringlet strB) => CompareRanges(strA, strB, StringComparison.CurrentCulture);
#endif

    /// <summary>Compares two views, optionally ignoring case, using culture-sensitive rules.</summary>
    public static int Compare(Stringlet strA, Stringlet strB, bool ignoreCase) =>
        Compare(strA, strB, ignoreCase ? StringComparison.CurrentCultureIgnoreCase : StringComparison.CurrentCulture);

    /// <summary>Compares two views using <paramref name="comparisonType"/>.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)] // a call copies both views
#endif
    public static int Compare(Stringlet strA, Stringlet strB, StringComparison comparisonType)
    {
        if (strA._value is null || strB._value is null)
        {
            CheckStringComparison(comparisonType);
            if (strA._value is null) return strB._value is null ? 0 : -1;
            return 1;
        }

        switch (comparisonType)
        {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
            case StringComparison.Ordinal:
                return DictionaryHashing.RuntimeHashes
                    ? CompareSpans(strA, strB)
                    : CompareOrdinalFramework(strA._value, strA._start, strA._length, strB._value, strB._start, strB._length);
            case StringComparison.OrdinalIgnoreCase:
                if (DictionaryHashing.RuntimeHashes
                    ? TryCompareSpansIgnoreCase(strA, strB, out int order)
                    : TryCompareAsciiIgnoreCaseFramework(strA._value, strA._start, strA._length, strB._value, strB._start, strB._length, out order))
                {
                    return order;
                }
                return CompareRanges(strA, strB, comparisonType);
            default:
                return CompareRanges(strA, strB, comparisonType);
#else
            case StringComparison.Ordinal:
                return CompareOrdinalCore(strA.AsSpan(), strB.AsSpan());
#if NET8_0_OR_GREATER
            case StringComparison.OrdinalIgnoreCase:
                return CompareIgnoreCase(strA.AsSpan(), strB.AsSpan());
#endif
#if NET6_0_OR_GREATER
            default:
                return strA.AsSpan().CompareTo(strB.AsSpan(), comparisonType);
#else
            case StringComparison.OrdinalIgnoreCase:
                if (AsciiIgnoreCase.TryCompare(strA.AsSpan(), strB.AsSpan(), out int result)) return result;
                return CompareRanges(strA, strB, comparisonType);
            default:
                return CompareRanges(strA, strB, comparisonType);
#endif
#endif
        }
    }

#if NET8_0_OR_GREATER
    /// <summary>
    /// ASCII text one character at a time, as the runtime does, after skipping what longer text has in common in vectors. From the first
    /// other character on, the runtime compares. In invariant mode .NET 8 orders such text wrongly ("\u00E9a" after "\u00E9C"); where the
    /// texts have the other characters in common this is right, and then differs from string.
    /// </summary>
    private static int CompareIgnoreCase(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        int length = Math.Min(a.Length, b.Length), i = 0;
        // Texts that differ in their first character, as most do when sorting, don't need the vectors.
        if (length >= CommonIgnoringCase.MinLength && (a[0] | 0x20) == (b[0] | 0x20))
        {
            i = CommonIgnoringCase.Length(a, b);
        }
        for (; i < length; i++)
        {
            uint c = a[i], d = b[i];
            if ((c | d) > 0x7F) return a.Slice(i).CompareTo(b.Slice(i), StringComparison.OrdinalIgnoreCase);
            if (c == d) continue;
            // Upper, not lower: the characters between the two alphabets sort after the letters.
            if (c - 'a' <= 'z' - 'a') c -= 0x20;
            if (d - 'a' <= 'z' - 'a') d -= 0x20;
            if (c != d) return (int)c - (int)d;
        }
        return a.Length - b.Length;
    }
#endif

    /// <summary>Compares two views using culture-specific rules and options.</summary>
    public static int Compare(Stringlet strA, Stringlet strB, CultureInfo? culture, CompareOptions options)
    {
        CompareInfo ci = (culture ?? CultureInfo.CurrentCulture).CompareInfo;
        if (strA._value is null || strB._value is null)
        {
            // Let CompareInfo validate options and produce the null ordering, exactly as string.Compare does.
            return ci.Compare(strA._value is null ? null : string.Empty, strB._value is null ? null : string.Empty, options);
        }
#if NET6_0_OR_GREATER
        return ci.Compare(strA.AsSpan(), strB.AsSpan(), options);
#else
        return CompareRanges(ci, strA, strB, options);
#endif
    }

    /// <summary>Compares two views, optionally ignoring case, using culture-specific rules.</summary>
    public static int Compare(Stringlet strA, Stringlet strB, bool ignoreCase, CultureInfo? culture) =>
        Compare(strA, strB, culture, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);

    /// <summary>Compares substrings of two views using culture-sensitive rules.</summary>
    public static int Compare(Stringlet strA, int indexA, Stringlet strB, int indexB, int length) =>
        Compare(strA, indexA, strB, indexB, length, ignoreCase: false);

    /// <summary>Compares substrings of two views, optionally ignoring case, using culture-sensitive rules.</summary>
    public static int Compare(Stringlet strA, int indexA, Stringlet strB, int indexB, int length, bool ignoreCase) =>
        Compare(strA, indexA, strB, indexB, length, CultureInfo.CurrentCulture, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);

    /// <summary>Compares substrings of two views, optionally ignoring case, using culture-specific rules.</summary>
    public static int Compare(Stringlet strA, int indexA, Stringlet strB, int indexB, int length, bool ignoreCase, CultureInfo? culture) =>
        Compare(strA, indexA, strB, indexB, length, culture, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);

    /// <summary>Compares substrings of two views using culture-specific rules and options.</summary>
    public static int Compare(Stringlet strA, int indexA, Stringlet strB, int indexB, int length, CultureInfo? culture, CompareOptions options)
    {
        CompareInfo ci = (culture ?? CultureInfo.CurrentCulture).CompareInfo;
#if NET6_0_OR_GREATER
        int lengthA = length;
        int lengthB = length;
        if (strA._value is not null) lengthA = Math.Min(lengthA, strA._length - indexA);
        if (strB._value is not null) lengthB = Math.Min(lengthB, strB._length - indexB);
        return CompareInfoCompare(ci, strA, indexA, lengthA, strB, indexB, lengthB, options);
#else
        if (strA._value is not null && strB._value is not null && HasTextToCompare(strA, indexA, strB, indexB, length))
        {
            return CompareRanges(ci, strA.FromAtMost(indexA, length), strB.FromAtMost(indexB, length), options);
        }
        return string.Compare(strA.ToStringOrNull(), indexA, strB.ToStringOrNull(), indexB, length, culture ?? CultureInfo.CurrentCulture, options);
#endif
    }

#if NET6_0_OR_GREATER
    /// <summary>Mirrors <c>CompareInfo.Compare(string, int, int, string, int, int, CompareOptions)</c> over views.</summary>
    private static int CompareInfoCompare(CompareInfo ci, Stringlet s1, int offset1, int length1, Stringlet s2, int offset2, int length2, CompareOptions options)
    {
        bool bad = s1._value is null ? (offset1 != 0 || length1 != 0) : !InRange(s1._length, offset1, length1);
        if (!bad) bad = s2._value is null ? (offset2 != 0 || length2 != 0) : !InRange(s2._length, offset2, length2);
        if (bad)
        {
            if (length1 < 0) throw new ArgumentOutOfRangeException("length1");
            if (length2 < 0) throw new ArgumentOutOfRangeException("length2");
            if (offset1 < 0) throw new ArgumentOutOfRangeException("offset1");
            if (offset2 < 0) throw new ArgumentOutOfRangeException("offset2");
            if (offset1 > (s1._value is null ? 0 : s1._length) - length1) throw new ArgumentOutOfRangeException("string1");
            throw new ArgumentOutOfRangeException("string2");
        }
        if (s1._value is null || s2._value is null)
        {
            return ci.Compare(s1._value is null ? null : string.Empty, s2._value is null ? null : string.Empty, options);
        }
        return ci.Compare(s1.AsSpan(offset1, length1), s2.AsSpan(offset2, length2), options);
    }
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool InRange(int sourceLength, int start, int length) =>
        (uint)start <= (uint)sourceLength && (uint)length <= (uint)(sourceLength - start);

    /// <summary>Compares substrings of two views using <paramref name="comparisonType"/>.</summary>
    public static int Compare(Stringlet strA, int indexA, Stringlet strB, int indexB, int length, StringComparison comparisonType)
    {
        CheckStringComparison(comparisonType);
        if (strA._value is null || strB._value is null)
        {
            if (strA._value is null) return strB._value is null ? 0 : -1;
            return 1;
        }
#if !NET6_0_OR_GREATER
        if (comparisonType != StringComparison.Ordinal)
        {
            // In-range arguments with something to compare are answered in place; every other combination goes to the
            // runtime, whose validation differs between .NET Framework and .NET Core.
            if (HasTextToCompare(strA, indexA, strB, indexB, length))
            {
                return Compare(strA.FromAtMost(indexA, length), strB.FromAtMost(indexB, length), comparisonType);
            }
            return string.Compare(strA.ToString(), indexA, strB.ToString(), indexB, length, comparisonType);
        }
#endif
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (HasTextToCompare(strA, indexA, strB, indexB, length) && !DictionaryHashing.RuntimeHashes)
        {
            return CompareOrdinalFramework(strA._value, strA._start + indexA, Math.Min(length, strA._length - indexA), strB._value, strB._start + indexB, Math.Min(length, strB._length - indexB));
        }
#endif
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (indexA < 0 || indexB < 0) throw new ArgumentOutOfRangeException(indexA < 0 ? nameof(indexA) : nameof(indexB));
        if (strA._length - indexA < 0 || strB._length - indexB < 0)
            throw new ArgumentOutOfRangeException(strA._length - indexA < 0 ? nameof(indexA) : nameof(indexB));
        if (length == 0) return 0;
        int lengthA = Math.Min(length, strA._length - indexA);
        int lengthB = Math.Min(length, strB._length - indexB);
        ReadOnlySpan<char> a = strA.AsSpan(indexA, lengthA);
        ReadOnlySpan<char> b = strB.AsSpan(indexB, lengthB);
        if (comparisonType == StringComparison.Ordinal) return CompareOrdinalCore(a, b);
#if NET6_0_OR_GREATER
        return a.CompareTo(b, comparisonType);
#else
        throw new InvalidOperationException(); // unreachable
#endif
    }

    /// <summary>Compares two views by the numeric values of their characters.</summary>
#if NET8_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)] // a call copies both views
#endif
    public static int CompareOrdinal(Stringlet strA, Stringlet strB)
    {
        if (strA._value is null || strB._value is null)
        {
            if (strA._value is null) return strB._value is null ? 0 : -1;
            return 1;
        }
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return DictionaryHashing.RuntimeHashes
            ? CompareSpans(strA, strB)
            : CompareOrdinalFramework(strA._value, strA._start, strA._length, strB._value, strB._start, strB._length);
#else
#if !NET6_0_OR_GREATER
        // .NET Framework: string's own comparison over the common length, then the lengths (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes)
        {
            int common = Math.Min(strA._length, strB._length);
            int result = common == 0 ? 0 : string.CompareOrdinal(strA._value, strA._start, strB._value, strB._start, common);
            return result != 0 ? result : strA._length - strB._length;
        }
#endif
        return CompareOrdinalCore(strA.AsSpan(), strB.AsSpan());
#endif
    }

    /// <summary>Compares substrings of two views by the numeric values of their characters.</summary>
    public static int CompareOrdinal(Stringlet strA, int indexA, Stringlet strB, int indexB, int length)
    {
        if (strA._value is null || strB._value is null)
        {
            if (strA._value is null) return strB._value is null ? 0 : -1;
            return 1;
        }
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (HasTextToCompare(strA, indexA, strB, indexB, length) && !DictionaryHashing.RuntimeHashes)
        {
            return CompareOrdinalFramework(strA._value, strA._start + indexA, Math.Min(length, strA._length - indexA), strB._value, strB._start + indexB, Math.Min(length, strB._length - indexB));
        }
#endif
#if !NET6_0_OR_GREATER
        return CompareOrdinalRanges(strA, indexA, strB, indexB, length);
#else
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (indexA < 0 || indexB < 0) throw new ArgumentOutOfRangeException(indexA < 0 ? nameof(indexA) : nameof(indexB));
        int lengthA = Math.Min(length, strA._length - indexA);
        int lengthB = Math.Min(length, strB._length - indexB);
        if (lengthA < 0 || lengthB < 0) throw new ArgumentOutOfRangeException(lengthA < 0 ? nameof(indexA) : nameof(indexB));
        if (length == 0) return 0;
        return CompareOrdinalCore(strA.AsSpan(indexA, lengthA), strB.AsSpan(indexB, lengthB));
#endif
    }

#if NET10_0_OR_GREATER
    private const int ShortCompareLimit = 32;
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CompareOrdinalCore(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
#if NET10_0_OR_GREATER
        // Up to 32 common characters, comparing four at a time as one 64-bit value beats SequenceCompareTo's vector
        // setup (as string.CompareOrdinal's own helper does). A single-step sweep puts the crossover at 32-33: at 32,
        // 6.6 against 10.0 ns. (On .NET 8 the same path made the 256-character comparison slower, so it is not used.)
        if (BitConverter.IsLittleEndian && Math.Min(a.Length, b.Length) <= ShortCompareLimit) return CompareOrdinalShort(a, b);
#endif
        return a.SequenceCompareTo(b);
    }

    #endregion

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void CheckStringComparison(StringComparison comparisonType)
    {
        if ((uint)comparisonType > (uint)StringComparison.OrdinalIgnoreCase) ThrowHelper.ThrowStringComparison();
    }
}
