using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

// Members added to System.String in .NET 11, ported to every target where their parameter types exist
// (Rune overloads need System.Text.Rune, so they exist on net6.0 and later). Semantics follow the .NET 11 source.
public readonly partial struct Stringlet
{
    #region char + StringComparison

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(char value, int startIndex, StringComparison comparisonType) => IndexOf(value, startIndex, _length - startIndex, comparisonType);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(char value, int startIndex, int count, StringComparison comparisonType)
    {
        switch (comparisonType)
        {
            case StringComparison.CurrentCulture:
            case StringComparison.CurrentCultureIgnoreCase:
                return CultureIndexOfChar(CultureInfo.CurrentCulture.CompareInfo, value, startIndex, count, CaseOptions(comparisonType));
            case StringComparison.InvariantCulture:
            case StringComparison.InvariantCultureIgnoreCase:
                return CultureIndexOfChar(CultureInfo.InvariantCulture.CompareInfo, value, startIndex, count, CaseOptions(comparisonType));
            case StringComparison.Ordinal:
                return IndexOf(value, startIndex, count);
            case StringComparison.OrdinalIgnoreCase:
                if (startIndex < 0 || startIndex > _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
                if (count < 0 || count > _length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
                int index = IndexOfCharOrdinalIgnoreCase(AsSpan(startIndex, count), value);
                return index < 0 ? index : startIndex + index;
            default:
                ThrowHelper.ThrowStringComparison();
                return -1;
        }
    }

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(char value, StringComparison comparisonType) => LastIndexOf(value, _length - 1, comparisonType);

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

    private static CompareOptions CaseOptions(StringComparison comparisonType) =>
        ((int)comparisonType & 1) != 0 ? CompareOptions.IgnoreCase : CompareOptions.None;

    // Mirrors CompareInfo.IndexOf(string, char, int, int, CompareOptions).
    private int CultureIndexOfChar(CompareInfo ci, char value, int startIndex, int count, CompareOptions options)
    {
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)(_length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
#if NET6_0_OR_GREATER
        ReadOnlySpan<char> valueChars = stackalloc char[1] { value };
        int result = ci.IndexOf(AsSpan(startIndex, count), valueChars, options);
#else
        int result = ci.IndexOf(ToString(startIndex, count), value, options);
#endif
        return result >= 0 ? result + startIndex : result;
    }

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
        string region = ToString(startIndex, count);
        int result = region.Length == 0 ? -1 : ci.LastIndexOf(region, value, region.Length - 1, region.Length, options);
#endif
        return result >= 0 ? result + startIndex : result;
    }

    private string ToString(int startIndex, int count) => count == 0 ? string.Empty : _value!.Substring(_start + startIndex, count);

    private static int IndexOfCharOrdinalIgnoreCase(ReadOnlySpan<char> source, char value)
    {
        if (value < 0x80)
        {
            char lower = (char)(value | 0x20);
            return IsAsciiLetter(value) ? source.IndexOfAny(lower, (char)(value & ~0x20)) : source.IndexOf(value);
        }
#if NET11_0_OR_GREATER
        ReadOnlySpan<char> valueChars = stackalloc char[1] { value };
        return source.IndexOf(valueChars, StringComparison.OrdinalIgnoreCase);
#else
        char upper = OrdinalCasing.ToUpper(value);
        for (int i = 0; i < source.Length; i++)
        {
            if (OrdinalCasing.ToUpper(source[i]) == upper) return i;
        }
        return -1;
#endif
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

    private static bool IsAsciiLetter(char c) => (uint)((c | 0x20) - 'a') <= 'z' - 'a';

    #endregion

    #region Ordinal casing

    /// <summary>
    /// Returns this view converted to uppercase using the simple, length-preserving casing rules of
    /// <see cref="StringComparison.OrdinalIgnoreCase"/>, like <c>string.ToUpperOrdinal()</c> on .NET 11.
    /// </summary>
#if NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet ToUpperOrdinal() => _length <= ShortOrdinalCasing ? ChangeCaseOrdinalShort(toUpper: true) : ChangeCaseOrdinal(toUpper: true);
#else
    public Stringlet ToUpperOrdinal() => ChangeCaseOrdinal(toUpper: true);
#endif

    /// <summary>Returns this view converted to lowercase using simple, length-preserving ordinal casing rules, like <c>string.ToLowerOrdinal()</c> on .NET 11.</summary>
#if NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet ToLowerOrdinal() => _length <= ShortOrdinalCasing ? ChangeCaseOrdinalShort(toUpper: false) : ChangeCaseOrdinal(toUpper: false);
#else
    public Stringlet ToLowerOrdinal() => ChangeCaseOrdinal(toUpper: false);
#endif

    private Stringlet ChangeCaseOrdinal(bool toUpper)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: read the string itself, four characters at a time (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return ChangeCaseOrdinalFramework(toUpper);
#endif
        ReadOnlySpan<char> source = AsSpan();
        int consumed = 0;
        while (consumed < source.Length)
        {
            char c = source[consumed];
            if (c >= 0x80 || (toUpper ? (uint)(c - 'a') <= 'z' - 'a' : (uint)(c - 'A') <= 'Z' - 'A')) break;
            consumed++;
        }
        if (consumed == source.Length) return this;

        string result = StringFactory.Create(_length, (this, consumed, toUpper), static (destination, state) =>
        {
            ReadOnlySpan<char> src = state.Item1.AsSpan();
            src.Slice(0, state.consumed).CopyTo(destination);
            OrdinalCasing.Change(src.Slice(state.consumed), destination.Slice(state.consumed), state.toUpper);
        });
        return new Stringlet(result);
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>
    /// <see cref="ChangeCaseOrdinal"/> on .NET Framework: finds the first change and converts ASCII text four characters
    /// at a time from the pinned string; text from the first non-ASCII character on goes to
    /// <see cref="OrdinalCasing.Change"/>. The fields are copied to locals and checked against their own string first,
    /// so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe Stringlet ChangeCaseOrdinalFramework(bool toUpper)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (length == 0) return this;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange("this");
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL, LaneBits = 0x0080_0080_0080_0080UL;
        char lo = toUpper ? 'a' : 'A';
        ulong firstLanes = LaneBits - lo * 0x0001_0001_0001_0001UL;
        ulong endLanes = LaneBits - (lo + 26u) * 0x0001_0001_0001_0001UL;
        string result;
        int i = 0;
        fixed (char* chars = text)
        {
            char* source = chars + start;
            for (; i <= length - 4; i += 4)
            {
                ulong x = *(ulong*)(source + i);
                if ((x & HighBits) != 0 || (((x + firstLanes) ^ (x + endLanes)) & LaneBits) != 0) break;
            }
            for (; i < length; i++)
            {
                char c = source[i];
                if (c >= 0x80 || (uint)(c - lo) <= 'z' - 'a') break;
            }
            if (i == length) return this;

            result = new string('\0', length);
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)i * sizeof(char));
                for (; i <= length - 4; i += 4)
                {
                    ulong x = *(ulong*)(source + i);
                    if ((x & HighBits) != 0) break;
                    *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & LaneBits) >> 2);
                }
                for (; i < length; i++)
                {
                    char c = source[i];
                    if (c >= 0x80) break;
                    destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                }
            }
        }
        if (i < length)
        {
            Span<char> destination = System.Runtime.InteropServices.MemoryMarshal.AsMemory(result.AsMemory()).Span;
            OrdinalCasing.Change(text.AsSpan(start + i, length - i), destination.Slice(i), toUpper);
        }
        return new Stringlet(result);
    }
#endif

#if NET8_0_OR_GREATER
#if NET10_0_OR_GREATER
    // Up to this length, ordinal casing checks and converts ASCII text four characters at a time in one inline loop,
    // instead of a scan per character and StringFactory.Create's state. (On .NET 8 the longer lengths got slower.)
    private const int ShortOrdinalCasing = 32;
#endif

    private const ulong AsciiLanes = 0xFF80_FF80_FF80_FF80;
    private const ulong LaneHighBits = 0x0080_0080_0080_0080;

    /// <summary>0x20 in each of the four characters of <paramref name="chars"/> (all ASCII) from <paramref name="first"/>
    /// up to, not including, <paramref name="end"/>: the bit that switches an ASCII letter's case.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong CaseBits(ulong chars, ulong first, ulong end) =>
        (((chars + LaneHighBits - first) ^ (chars + LaneHighBits - end)) & LaneHighBits) >> 2;

#if NET10_0_OR_GREATER
    private Stringlet ChangeCaseOrdinalShort(bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length;
        ref char s = ref MemoryMarshal.GetReference(src);
        char firstLetter = toUpper ? 'a' : 'A';
        ulong first = firstLetter * 0x0001_0001_0001_0001UL;
        ulong end = (firstLetter + 26UL) * 0x0001_0001_0001_0001UL;

        // The first character that changes or is not ASCII.
        int i = 0;
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0 || CaseBits(chars, first, end) != 0) break;
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c >= 0x80 || (uint)(c - firstLetter) < 26) break;
        }
        if (i == n) return this;

        string result = StringFactory.AllocateForFill(n, out Span<char> destination);
        ref char d = ref MemoryMarshal.GetReference(destination);
        src.Slice(0, i).CopyTo(destination);
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0) break;
            Unsafe.WriteUnaligned(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref d, i)), chars ^ CaseBits(chars, first, end));
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c >= 0x80)
            {
                OrdinalCasing.Change(src.Slice(i), destination.Slice(i), toUpper);
                break;
            }
            Unsafe.Add(ref d, i) = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
        }
        return new Stringlet(result);
    }
#endif
#endif

    #endregion

#if NETCOREAPP3_0_OR_GREATER
    #region Rune overloads

    /// <summary>Determines whether <paramref name="value"/> occurs within this view (ordinal).</summary>
    public bool Contains(Rune value) => value.IsBmp ? Contains((char)value.Value) : Contains(value, StringComparison.Ordinal);

    /// <summary>Determines whether <paramref name="value"/> occurs within this view using <paramref name="comparisonType"/>.</summary>
    public bool Contains(Rune value, StringComparison comparisonType) => IndexOf(value, comparisonType) >= 0;

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> (ordinal).</summary>
    public int IndexOf(Rune value) => IndexOf(value, StringComparison.Ordinal);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/> (ordinal).</summary>
    public int IndexOf(Rune value, int startIndex) => IndexOf(value, startIndex, StringComparison.Ordinal);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c> (ordinal).</summary>
    public int IndexOf(Rune value, int startIndex, int count) => IndexOf(value, startIndex, count, StringComparison.Ordinal);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(Rune value, StringComparison comparisonType) => IndexOf(value, 0, comparisonType);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(Rune value, int startIndex, StringComparison comparisonType) => IndexOf(value, startIndex, _length - startIndex, comparisonType);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(Rune value, int startIndex, int count, StringComparison comparisonType)
    {
        if (startIndex < 0 || startIndex > _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (count < 0 || count > _length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        Span<char> buffer = stackalloc char[2];
        ReadOnlySpan<char> valueChars = buffer.Slice(0, value.EncodeToUtf16(buffer));
        int index = AsSpan(startIndex, count).IndexOf(valueChars, comparisonType);
        return index < 0 ? index : startIndex + index;
    }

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

    /// <summary>Returns a view in which every occurrence of <paramref name="oldRune"/> is replaced by <paramref name="newRune"/> (ordinal).</summary>
    public Stringlet Replace(Rune oldRune, Rune newRune) =>
        oldRune.IsBmp && newRune.IsBmp
            ? Replace((char)oldRune.Value, (char)newRune.Value)
            : Replace(new Stringlet(oldRune.ToString()), new Stringlet(newRune.ToString()));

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
