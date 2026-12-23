using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

// Search members. Each mirrors the corresponding System.String member (as of .NET 10): same overloads, same defaults
// (culture-sensitive where string is), same argument validation. Indices are relative to this view.
// On netstandard2.0, culture-sensitive work on a partial view materializes a string so results match the running
// runtime's string implementation exactly. OrdinalIgnoreCase work is done in place when the text it needs is ASCII, on
// which every runtime agrees (Internal/AsciiIgnoreCase), and materializes otherwise. Ordinal work never allocates, except
// LastIndexOf(string) with arguments at the edges (empty value, index at the end), where runtimes differ and the running
// runtime decides.
public readonly partial struct Stringlet
{
    #region Contains

    /// <summary>Returns whether <paramref name="value"/> occurs within this view (ordinal).</summary>
    public bool Contains(Stringlet value)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        return AsSpan().IndexOf(value.AsSpan()) >= 0;
    }

    /// <summary>Returns whether <paramref name="value"/> occurs within this view using <paramref name="comparisonType"/>.</summary>
    public bool Contains(Stringlet value, StringComparison comparisonType) => IndexOf(value, comparisonType) >= 0;

    /// <summary>Returns whether <paramref name="value"/> occurs within this view (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(char value) => IndexOf(value) >= 0;

    /// <summary>Returns whether <paramref name="value"/> occurs within this view using <paramref name="comparisonType"/>.</summary>
    public bool Contains(char value, StringComparison comparisonType) => IndexOf(value, comparisonType) != -1;

    #endregion

    #region StartsWith / EndsWith

    /// <summary>Determines whether this view starts with <paramref name="value"/> using culture-sensitive rules, like <see cref="string.StartsWith(string)"/>.</summary>
    public bool StartsWith(Stringlet value) => StartsWith(value, StringComparison.CurrentCulture);

    /// <summary>Determines whether this view starts with <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public bool StartsWith(Stringlet value, StringComparison comparisonType)
    {
#if !NET6_0_OR_GREATER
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
#if !NET6_0_OR_GREATER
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

    #endregion

    #region IndexOf (char)

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/>, or -1 (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int IndexOf(char value)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework, short views: string's own search over the view's range (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length >= DictionaryHashing.CharSearchCutoff) return IndexOfSpan(value);
            if (_length == 0) return -1;
            int found = _value!.IndexOf(value, _start, _length);
            return found < 0 ? -1 : found - _start;
        }
#endif
        return AsSpan().IndexOf(value);
    }

#if !NET6_0_OR_GREATER
    // The span path out of line, so the short-view path above stays small on .NET Framework, whose JIT otherwise slows
    // the whole method down (measured: IndexOf on 8 characters, 12.8 ns inline against 7.4 ns out of line).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int IndexOfSpan(char value) => AsSpan().IndexOf(value);
#endif

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/>, or -1 (ordinal).</summary>
    public int IndexOf(char value, int startIndex) => IndexOf(value, startIndex, _length - startIndex);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>, or -1.</summary>
    public int IndexOf(char value, StringComparison comparisonType)
    {
        switch (comparisonType)
        {
            case StringComparison.Ordinal:
                return IndexOf(value);
#if NET6_0_OR_GREATER
            case StringComparison.CurrentCulture:
            case StringComparison.CurrentCultureIgnoreCase:
            case StringComparison.InvariantCulture:
            case StringComparison.InvariantCultureIgnoreCase:
            case StringComparison.OrdinalIgnoreCase:
                return AsSpan().IndexOf(MemoryMarshal.CreateReadOnlySpan(ref value, 1), comparisonType);
#else
            case StringComparison.OrdinalIgnoreCase:
                Span<char> one = stackalloc char[1];
                one[0] = value;
                if (AsciiIgnoreCase.TryIndexOf(AsSpan(), one, out int index)) return index;
                return ToString().IndexOf(value.ToString(), comparisonType);
            case StringComparison.CurrentCulture:
            case StringComparison.CurrentCultureIgnoreCase:
            case StringComparison.InvariantCulture:
            case StringComparison.InvariantCultureIgnoreCase:
                return ToString().IndexOf(value.ToString(), comparisonType);
#endif
            default:
                ThrowHelper.ThrowStringComparison();
                return -1;
        }
    }

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c>, or -1 (ordinal).</summary>
    public int IndexOf(char value, int startIndex, int count)
    {
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)(_length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        int result = _value is null ? -1 : _value.AsSpan(_start + startIndex, count).IndexOf(value);
        return result < 0 ? result : result + startIndex;
    }

    #endregion

    #region IndexOfAny

    /// <summary>Returns the index of the first occurrence of any character in <paramref name="anyOf"/>, or -1 (ordinal).</summary>
    public int IndexOfAny(char[] anyOf)
    {
        if (anyOf is null) ThrowHelper.ThrowArgumentNull(nameof(anyOf));
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length >= DictionaryHashing.AnySearchCutoff) return IndexOfAnySpan(anyOf);
            if (_length == 0) return -1;
            int found = _value!.IndexOfAny(anyOf, _start, _length);
            return found < 0 ? -1 : found - _start;
        }
#endif
        return SearchHelpers.IndexOfAny(AsSpan(), anyOf);
    }

#if !NET6_0_OR_GREATER
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int IndexOfAnySpan(char[] anyOf) => SearchHelpers.IndexOfAny(AsSpan(), anyOf);
#endif

    /// <summary>Returns the index of the first occurrence of any character in <paramref name="anyOf"/> at or after <paramref name="startIndex"/>, or -1.</summary>
    public int IndexOfAny(char[] anyOf, int startIndex) => IndexOfAny(anyOf, startIndex, _length - startIndex);

    /// <summary>Returns the index of the first occurrence of any character in <paramref name="anyOf"/> within <c>[startIndex, startIndex + count)</c>, or -1.</summary>
    public int IndexOfAny(char[] anyOf, int startIndex, int count)
    {
        if (anyOf is null) ThrowHelper.ThrowArgumentNull(nameof(anyOf));
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)(_length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        int result = SearchHelpers.IndexOfAny(AsSpan().Slice(startIndex, count), anyOf);
        return result < 0 ? result : result + startIndex;
    }

    #endregion

    #region IndexOf (string)

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> using culture-sensitive rules, like <see cref="string.IndexOf(string)"/>.</summary>
    public int IndexOf(Stringlet value) => IndexOf(value, StringComparison.CurrentCulture);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/> (culture-sensitive).</summary>
    public int IndexOf(Stringlet value, int startIndex) => IndexOf(value, startIndex, StringComparison.CurrentCulture);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c> (culture-sensitive).</summary>
    public int IndexOf(Stringlet value, int startIndex, int count) =>
#if NET6_0_OR_GREATER
        IndexOf(value, startIndex, count, StringComparison.CurrentCulture);
#else
        value._value is null
            ? ToString().IndexOf(null!, startIndex, count) // validation order differs between runtimes
            : IndexOf(value, startIndex, count, StringComparison.CurrentCulture);
#endif

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
#if NET6_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int IndexOf(Stringlet value, StringComparison comparisonType)
    {
        // The ordinal searches over the whole view, inlined at the call site: no copies of the 16-byte views to pass
        // them (Windows x64 passes larger structs through a copy), and none of the range checks of the general overload.
        if (value._value is not null)
        {
            if (comparisonType == StringComparison.Ordinal) return AsSpan().IndexOf(value.AsSpan());
            if (comparisonType == StringComparison.OrdinalIgnoreCase) return AsSpan().IndexOf(value.AsSpan(), StringComparison.OrdinalIgnoreCase);
        }
        return IndexOf(value, 0, _length, comparisonType);
    }
#else
    public int IndexOf(Stringlet value, StringComparison comparisonType) => IndexOf(value, 0, _length, comparisonType);
#endif

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(Stringlet value, int startIndex, StringComparison comparisonType) => IndexOf(value, startIndex, _length - startIndex, comparisonType);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c> using <paramref name="comparisonType"/>.</summary>
    public int IndexOf(Stringlet value, int startIndex, int count, StringComparison comparisonType)
    {
#if !NET6_0_OR_GREATER
        // Argument-validation order differs between .NET Framework and .NET Core; on error paths defer to the running runtime.
        if (value._value is null || (uint)comparisonType > (uint)StringComparison.OrdinalIgnoreCase)
        {
            return ToString().IndexOf(value.ToStringOrNull()!, startIndex, count, comparisonType);
        }
#else
        if ((uint)comparisonType > (uint)StringComparison.OrdinalIgnoreCase)
        {
            if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
            ThrowHelper.ThrowStringComparison();
        }
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
#endif
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)(_length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));

        ReadOnlySpan<char> source = AsSpan().Slice(startIndex, count);
        int result;
        if (comparisonType == StringComparison.Ordinal)
        {
            result = source.IndexOf(value.AsSpan());
        }
        else
        {
#if NET6_0_OR_GREATER
            result = source.IndexOf(value.AsSpan(), comparisonType);
#else
            // An empty value's answer is the runtime's (see the file header); ASCII text is searched in place.
            if (comparisonType != StringComparison.OrdinalIgnoreCase || value._length == 0 ||
                !AsciiIgnoreCase.TryIndexOf(source, value.AsSpan(), out result))
            {
                return ToString().IndexOf(value.ToString(), startIndex, count, comparisonType);
            }
#endif
        }
        return result >= 0 ? result + startIndex : result;
    }

    #endregion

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

#if !NET6_0_OR_GREATER
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int LastIndexOfSpan(char value) => AsSpan().LastIndexOf(value);
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/>, or -1 (ordinal).</summary>
    public int LastIndexOf(char value, int startIndex) => LastIndexOf(value, startIndex, startIndex + 1);

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters, or -1.</summary>
    public int LastIndexOf(char value, int startIndex, int count)
    {
        if (_length == 0) return -1;
        if ((uint)startIndex >= (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)startIndex + 1) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        int startSearchAt = startIndex + 1 - count;
        int result = _value!.AsSpan(_start + startSearchAt, count).LastIndexOf(value);
        return result < 0 ? result : result + startSearchAt;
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
            if (_length >= DictionaryHashing.AnySearchCutoff) return LastIndexOfAnySpan(anyOf);
            if (_length == 0) return -1;
            int found = _value!.LastIndexOfAny(anyOf, _start + _length - 1, _length);
            return found < 0 ? -1 : found - _start;
        }
#endif
        return SearchHelpers.LastIndexOfAny(AsSpan(), anyOf);
    }

#if !NET6_0_OR_GREATER
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int LastIndexOfAnySpan(char[] anyOf) => SearchHelpers.LastIndexOfAny(AsSpan(), anyOf);
#endif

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
        int result = SearchHelpers.LastIndexOfAny(_value!.AsSpan(_start + startSearchAt, count), anyOf);
        return result < 0 ? result : result + startSearchAt;
    }

    #endregion

    #region LastIndexOf (string)

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using culture-sensitive rules, like <see cref="string.LastIndexOf(string)"/>.</summary>
    public int LastIndexOf(Stringlet value) =>
#if NET6_0_OR_GREATER
        LastIndexOf(value, _length - 1, _length, StringComparison.CurrentCulture);
#else
        ToString().LastIndexOf(value.ToStringOrNull()!); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> (culture-sensitive).</summary>
    public int LastIndexOf(Stringlet value, int startIndex) =>
#if NET6_0_OR_GREATER
        LastIndexOf(value, startIndex, startIndex + 1, StringComparison.CurrentCulture);
#else
        ToString().LastIndexOf(value.ToStringOrNull()!, startIndex); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> searching backward from <paramref name="startIndex"/> over <paramref name="count"/> characters (culture-sensitive).</summary>
    public int LastIndexOf(Stringlet value, int startIndex, int count) =>
#if NET6_0_OR_GREATER
        LastIndexOf(value, startIndex, count, StringComparison.CurrentCulture);
#else
        ToString().LastIndexOf(value.ToStringOrNull()!, startIndex, count); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(Stringlet value, StringComparison comparisonType) =>
#if NET6_0_OR_GREATER
        // Ordinal, over the whole non-empty view for a non-empty value: the span search itself, without going through
        // CompareInfo (the empty cases keep string's fix-ups below).
        comparisonType == StringComparison.Ordinal && value._length != 0 && _length != 0
            ? AsSpan().LastIndexOf(value.AsSpan())
            : LastIndexOf(value, _length - 1, _length, comparisonType);
#else
        TryLastIndexOfInPlace(value, _length - 1, _length, comparisonType, out int result)
            ? result
            : ToString().LastIndexOf(value.ToStringOrNull()!, comparisonType); // .NET Framework validates each overload differently; defer to the running runtime.
#endif

    /// <summary>Returns the index of the last occurrence of <paramref name="value"/> at or before <paramref name="startIndex"/> using <paramref name="comparisonType"/>.</summary>
    public int LastIndexOf(Stringlet value, int startIndex, StringComparison comparisonType) =>
#if NET6_0_OR_GREATER
        LastIndexOf(value, startIndex, startIndex + 1, comparisonType);
#else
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

#if !NET6_0_OR_GREATER
    /// <summary>
    /// <c>LastIndexOf(value, startIndex, count, comparisonType)</c> for the arguments every runtime treats alike: a
    /// non-empty value, a non-empty view, <c>0 &lt;= startIndex &lt; Length</c> and <c>0 &lt; count &lt;= startIndex + 1</c>,
    /// with <see cref="StringComparison.Ordinal"/>, or <see cref="StringComparison.OrdinalIgnoreCase"/> on ASCII text.
    /// The answer is then the last match lying entirely in <c>[startIndex - count + 1, startIndex]</c>. Returns
    /// <see langword="false"/> for anything else, which the caller passes to the running runtime unchanged.
    /// </summary>
    private bool TryLastIndexOfInPlace(Stringlet value, int startIndex, int count, StringComparison comparisonType, out int result)
    {
        result = -1;
        if (value._value is null || value._length == 0 || _length == 0) return false;
        if ((uint)startIndex >= (uint)_length || count <= 0 || count > startIndex + 1) return false;
        int regionStart = startIndex - count + 1;
        ReadOnlySpan<char> region = AsSpan(regionStart, count);
        int found;
        if (comparisonType == StringComparison.Ordinal)
        {
            found = region.LastIndexOf(value.AsSpan());
        }
        else if (comparisonType != StringComparison.OrdinalIgnoreCase || !AsciiIgnoreCase.TryLastIndexOf(region, value.AsSpan(), out found))
        {
            return false;
        }
        result = found < 0 ? -1 : found + regionStart;
        return true;
    }
#endif
}
