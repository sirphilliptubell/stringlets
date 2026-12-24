using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    #region Equality

    /// <summary>Determines whether this view and <paramref name="value"/> have the same characters (ordinal). The null state equals only the null state.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(Stringlet value)
    {
        if (_value is null) return value._value is null;
        if (value._value is null || _length != value._length) return false;
        if (ReferenceEquals(_value, value._value) && _start == value._start) return true;
#if !NET6_0_OR_GREATER
        // .NET Framework: string's own comparison over the two ranges, not portable spans (changes netframework-fast-path,
        // perf-parity-round-1).
        // An empty range is not compared: .NET Framework's CompareOrdinal does not report two of them equal. Long views
        // compare faster as spans.
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length >= DictionaryHashing.CompareCutoff) return SequenceEqualSpan(value);
            return _length == 0 || string.CompareOrdinal(_value, _start, value._value, value._start, _length) == 0;
        }
#endif
        return AsSpan().SequenceEqual(value.AsSpan());
    }

#if !NET6_0_OR_GREATER
    // The span path out of line, so the short-view path above stays small on .NET Framework, whose JIT otherwise slows
    // the whole method down (measured: IndexOf on 8 characters, 12.8 ns inline against 7.4 ns out of line).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool SequenceEqualSpan(Stringlet value) => AsSpan().SequenceEqual(value.AsSpan());
#endif

    /// <summary>Determines whether this view has the same characters as <paramref name="value"/> (ordinal). The null state equals only <see langword="null"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(string? value)
    {
        if (_value is null) return value is null;
        if (value is null || _length != value.Length) return false;
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length >= DictionaryHashing.CompareCutoff) return SequenceEqualSpan(value);
            return _length == 0 || string.CompareOrdinal(_value, _start, value, 0, _length) == 0;
        }
#endif
        return AsSpan().SequenceEqual(value.AsSpan());
    }

#if !NET6_0_OR_GREATER
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool SequenceEqualSpan(string value) => AsSpan().SequenceEqual(value.AsSpan());
#endif

    /// <summary>
    /// Determines whether <paramref name="obj"/> is a <see cref="Stringlet"/> or a <see cref="string"/> with the same characters (ordinal).
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        Stringlet s => Equals(s),
        string str => Equals(str),
        null => false,
        _ => false,
    };

    /// <summary>Determines whether this view and <paramref name="value"/> have the same characters under <paramref name="comparisonType"/>.</summary>
    public bool Equals(Stringlet value, StringComparison comparisonType)
    {
        if (_value is null || value._value is null)
        {
            CheckStringComparison(comparisonType);
            return _value is null && value._value is null;
        }
        return EqualsCore(this, value, comparisonType);
    }

    /// <summary>Determines whether two views have the same characters (ordinal).</summary>
    public static bool Equals(Stringlet a, Stringlet b) => a.Equals(b);

    /// <summary>Determines whether two views have the same characters under <paramref name="comparisonType"/>.</summary>
    public static bool Equals(Stringlet a, Stringlet b, StringComparison comparisonType) => a.Equals(b, comparisonType);

#if NET6_0_OR_GREATER
    private static bool EqualsCore(Stringlet a, Stringlet b, StringComparison comparisonType)
#else
    // By reference on .NET Framework: copying the two 16-byte views costs about 11 ns there (on .NET 10 by reference
    // was slightly slower).
    private static bool EqualsCore(in Stringlet a, in Stringlet b, StringComparison comparisonType)
#endif
    {
        switch (comparisonType)
        {
            case StringComparison.Ordinal:
                CheckStringComparison(comparisonType);
                return a._length == b._length && a.AsSpan().SequenceEqual(b.AsSpan());
#if NET6_0_OR_GREATER
            default:
                return a.AsSpan().Equals(b.AsSpan(), comparisonType);
#else
            case StringComparison.OrdinalIgnoreCase:
                // Case folding never changes length, on any runtime; ASCII text is decided in place (AsciiIgnoreCase).
                if (a._length != b._length) return false;
#if STRINGLET_UNSAFE
                // .NET Framework: the ASCII check reads the strings themselves, four characters at a time (ADR 0004).
                if (!DictionaryHashing.RuntimeHashes)
                {
                    if (TryEqualsAsciiIgnoreCaseFramework(a, b, out bool same)) return same;
                }
                else
#endif
                if (AsciiIgnoreCase.TryEquals(a.AsSpan(), b.AsSpan(), out bool equal)) return equal;
                // Compare the two ranges in place, without copying either to a string. (Equal lengths: equal means 0.)
                return a._length == 0 || string.Compare(a._value, a._start, b._value, b._start, a._length, StringComparison.OrdinalIgnoreCase) == 0;
            default:
                return string.Equals(a.ToString(), b.ToString(), comparisonType);
#endif
        }
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>
    /// <see cref="AsciiIgnoreCase.TryEquals"/> on .NET Framework, from the pinned strings four characters at a time:
    /// decides (returns true) unless it meets a non-ASCII character before a difference. Two ASCII characters that
    /// differ ignoring case decide the comparison, whatever follows. The fields are copied to locals and checked
    /// against their own strings first, so a torn view throws instead of reading past it.
    /// </summary>
    private static unsafe bool TryEqualsAsciiIgnoreCaseFramework(in Stringlet a, in Stringlet b, out bool equal)
    {
        string? textA = a._value, textB = b._value;
        int startA = a._start, startB = b._start, length = a._length;
        if (textA is null || textB is null || length != b._length
            || (uint)startA > (uint)textA.Length || (uint)length > (uint)(textA.Length - startA)
            || (uint)startB > (uint)textB.Length || (uint)length > (uint)(textB.Length - startB))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(a));
        }
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL, LaneBits = 0x0080_0080_0080_0080UL;
        const ulong UpperFirst = LaneBits - 'A' * 0x0001_0001_0001_0001UL, UpperEnd = LaneBits - ('Z' + 1) * 0x0001_0001_0001_0001UL;
        fixed (char* charsA = textA)
        fixed (char* charsB = textB)
        {
            char* x = charsA + startA, y = charsB + startB;
            int i = 0;
            for (; i <= length - 4; i += 4)
            {
                ulong u = *(ulong*)(x + i), v = *(ulong*)(y + i);
                if (((u | v) & HighBits) != 0) goto Undecided;
                if (u != v)
                {
                    // Lower-case the upper-case letters of both and compare again.
                    u ^= (((u + UpperFirst) ^ (u + UpperEnd)) & LaneBits) >> 2;
                    v ^= (((v + UpperFirst) ^ (v + UpperEnd)) & LaneBits) >> 2;
                    if (u != v)
                    {
                        equal = false;
                        return true;
                    }
                }
            }
            for (; i < length; i++)
            {
                char c = x[i], d = y[i];
                if ((c | d) > 0x7F) goto Undecided;
                if (c != d && ((c | 0x20) != (d | 0x20) || (uint)((c | 0x20) - 'a') > 'z' - 'a'))
                {
                    equal = false;
                    return true;
                }
            }
        }
        equal = true;
        return true;
    Undecided:
        equal = false;
        return false;
    }
#endif

    /// <summary>Determines whether two views have the same characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(Stringlet left, Stringlet right) => left.Equals(right);

    /// <summary>Determines whether two views have different characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(Stringlet left, Stringlet right) => !left.Equals(right);

    /// <summary>Determines whether a view and a string have the same characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(Stringlet left, string? right) => left.Equals(right);

    /// <summary>Determines whether a view and a string have different characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(Stringlet left, string? right) => !left.Equals(right);

    /// <summary>Determines whether a string and a view have the same characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(string? left, Stringlet right) => right.Equals(left);

    /// <summary>Determines whether a string and a view have different characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(string? left, Stringlet right) => !right.Equals(left);

    #endregion

    #region Hashing

    /// <summary>
    /// Returns the hash code for this view's characters. It equals <see cref="string.GetHashCode()"/> of the equivalent string
    /// in the same process, on every supported runtime. The null state returns 0.
    /// </summary>
    public override int GetHashCode()
    {
        string? value = _value;
        if (value is null) return 0;
        if (_length == value.Length) return value.GetHashCode();
        return StringletHashing.GetHashCode(value, _start, _length);
    }

    /// <summary>Returns the hash code for this view's characters under <paramref name="comparisonType"/>, matching <c>string.GetHashCode(StringComparison)</c>.</summary>
    public int GetHashCode(StringComparison comparisonType)
    {
        if (comparisonType == StringComparison.Ordinal) return GetHashCode();
        return StringletHashing.GetHashCode(this, comparisonType);
    }

    /// <summary>Returns the hash code of <paramref name="value"/>, matching <c>string.GetHashCode()</c> for the same characters.</summary>
    public static int GetHashCode(ReadOnlySpan<char> value) => StringletHashing.GetHashCode(value);

    /// <summary>Returns the hash code of <paramref name="value"/> under <paramref name="comparisonType"/>.</summary>
    public static int GetHashCode(ReadOnlySpan<char> value, StringComparison comparisonType) =>
        comparisonType == StringComparison.Ordinal
            ? StringletHashing.GetHashCode(value)
            : StringletHashing.GetHashCode(new Stringlet(value), comparisonType);

    #endregion

    #region Ordering

    /// <summary>Compares this view with <paramref name="strB"/> using culture-sensitive rules, like <see cref="string.CompareTo(string)"/>.</summary>
    public int CompareTo(Stringlet strB) => Compare(this, strB, StringComparison.CurrentCulture);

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
    public static int Compare(Stringlet strA, Stringlet strB) => Compare(strA, strB, StringComparison.CurrentCulture);

    /// <summary>Compares two views, optionally ignoring case, using culture-sensitive rules.</summary>
    public static int Compare(Stringlet strA, Stringlet strB, bool ignoreCase) =>
        Compare(strA, strB, ignoreCase ? StringComparison.CurrentCultureIgnoreCase : StringComparison.CurrentCulture);

    /// <summary>Compares two views using <paramref name="comparisonType"/>.</summary>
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
            case StringComparison.Ordinal:
                return CompareOrdinalCore(strA.AsSpan(), strB.AsSpan());
#if NET6_0_OR_GREATER
            default:
                return strA.AsSpan().CompareTo(strB.AsSpan(), comparisonType);
#else
            case StringComparison.OrdinalIgnoreCase:
                if (AsciiIgnoreCase.TryCompare(strA.AsSpan(), strB.AsSpan(), out int result)) return result;
                return string.Compare(strA.ToString(), strB.ToString(), comparisonType);
            default:
                return string.Compare(strA.ToString(), strB.ToString(), comparisonType);
#endif
        }
    }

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
        return ci.Compare(strA.ToString(), strB.ToString(), options);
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
            // In-range arguments with something to compare are answered in place for ASCII text; every other
            // combination goes to the runtime, whose validation differs between .NET Framework and .NET Core.
            if (comparisonType == StringComparison.OrdinalIgnoreCase && length > 0 && indexA >= 0 && indexB >= 0 &&
                indexA < strA._length && indexB < strB._length &&
                AsciiIgnoreCase.TryCompare(
                    strA.AsSpan(indexA, Math.Min(length, strA._length - indexA)),
                    strB.AsSpan(indexB, Math.Min(length, strB._length - indexB)),
                    out int result))
            {
                return result;
            }
            return string.Compare(strA.ToString(), indexA, strB.ToString(), indexB, length, comparisonType);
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
    public static int CompareOrdinal(Stringlet strA, Stringlet strB)
    {
        if (strA._value is null || strB._value is null)
        {
            if (strA._value is null) return strB._value is null ? 0 : -1;
            return 1;
        }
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
    }

    /// <summary>Compares substrings of two views by the numeric values of their characters.</summary>
    public static int CompareOrdinal(Stringlet strA, int indexA, Stringlet strB, int indexB, int length)
    {
        if (strA._value is null || strB._value is null)
        {
            if (strA._value is null) return strB._value is null ? 0 : -1;
            return 1;
        }
#if !NET6_0_OR_GREATER
        // .NET Framework's native implementation has quirks (e.g. non-zero results for length 0); defer to the running runtime.
        return string.CompareOrdinal(strA.ToString(), indexA, strB.ToString(), indexB, length);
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

#if NET10_0_OR_GREATER
    private const int ShortCompareLimit = 32;

    /// <summary>Ordinal comparison of spans with at most <see cref="ShortCompareLimit"/> common characters (little-endian).</summary>
    private static int CompareOrdinalShort(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        int common = Math.Min(a.Length, b.Length);
        ref char ra = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(a);
        ref char rb = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(b);
        int i = 0;
        // Reads stay within the first `common` characters of each span.
        for (; i <= common - 4; i += 4)
        {
            ulong x = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref ra, i)));
            ulong y = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref rb, i)));
            if (x != y)
            {
                i += System.Numerics.BitOperations.TrailingZeroCount(x ^ y) >> 4; // first differing char, little-endian
                return Unsafe.Add(ref ra, i) - Unsafe.Add(ref rb, i);
            }
        }
        for (; i < common; i++)
        {
            int d = Unsafe.Add(ref ra, i) - Unsafe.Add(ref rb, i);
            if (d != 0) return d;
        }
        return a.Length - b.Length;
    }
#endif

    #endregion

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void CheckStringComparison(StringComparison comparisonType)
    {
        if ((uint)comparisonType > (uint)StringComparison.OrdinalIgnoreCase) ThrowHelper.ThrowStringComparison();
    }
}
