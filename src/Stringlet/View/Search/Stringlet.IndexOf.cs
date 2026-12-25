using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

// Search members. Each mirrors the corresponding System.String member (as of .NET 10): same overloads, same defaults
// (culture-sensitive where string is), same argument validation. Indices are relative to this view.
// On netstandard2.0, culture-sensitive work is string's own search over the view's range of its string, so results match
// the running runtime exactly without copying the view; only the value is copied, when it is part of a string. So is
// OrdinalIgnoreCase work, except on ASCII text, on which every runtime agrees: that is searched in place. Empty views and
// values, where runtimes differ, materialize. Ordinal work never allocates, except
// LastIndexOf(string) with arguments at the edges (empty value, index at the end), where runtimes differ and the running
// runtime decides.
// The Rune overloads, and the char overloads that take both a range and a comparison, came with .NET 11; they follow its
// source. Rune overloads need System.Text.Rune, so netstandard2.0 doesn't have them.
public readonly partial struct Stringlet
{
    #region Contains

    /// <summary>Returns whether <paramref name="value"/> occurs within this view (ordinal).</summary>
    public bool Contains(Stringlet value)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
#if NET6_0_OR_GREATER
        return AsSpan().IndexOf(value.AsSpan()) >= 0;
#else
        return IndexOfOrdinalInRange(value, 0, _length) >= 0;
#endif
    }

    /// <summary>Returns whether <paramref name="value"/> occurs within this view using <paramref name="comparisonType"/>.</summary>
#if NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)] // as IndexOf: a call copies both views
#endif
    public bool Contains(Stringlet value, StringComparison comparisonType) => IndexOf(value, comparisonType) >= 0;

    /// <summary>Returns whether <paramref name="value"/> occurs within this view (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#if NET8_0_OR_GREATER
    public bool Contains(char value) => AsSpan().Contains(value);
#else
    public bool Contains(char value) => IndexOf(value) >= 0;
#endif

    /// <summary>Returns whether <paramref name="value"/> occurs within this view using <paramref name="comparisonType"/>.</summary>
    public bool Contains(char value, StringComparison comparisonType) => IndexOf(value, comparisonType) != -1;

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
            case StringComparison.OrdinalIgnoreCase when value < 0x80:
                return IndexOfCharOrdinalIgnoreCase(AsSpan(), value);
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
                return _length == 0 ? -1 : IndexOfInRange(value.ToString(), 0, _length, comparisonType);
            case StringComparison.CurrentCulture:
            case StringComparison.CurrentCultureIgnoreCase:
            case StringComparison.InvariantCulture:
            case StringComparison.InvariantCultureIgnoreCase:
                return _length == 0 ? string.Empty.IndexOf(value.ToString(), comparisonType) : IndexOfInRange(value.ToString(), 0, _length, comparisonType);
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
#if NET6_0_OR_GREATER
        int result = _value is null ? -1 : _value.AsSpan(_start + startIndex, count).IndexOf(value);
#else
        // .NET Framework: the range as a view, whose search reads the string and not a portable span.
        int result = SliceUnchecked(startIndex, count).IndexOf(value);
#endif
        return result < 0 ? result : result + startIndex;
    }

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

    #endregion

    #region IndexOfAny

    /// <summary>Returns the index of the first occurrence of any character in <paramref name="anyOf"/>, or -1 (ordinal).</summary>
    public int IndexOfAny(char[] anyOf)
    {
        if (anyOf is null) ThrowHelper.ThrowArgumentNull(nameof(anyOf));
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (_length == 0) return -1;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
            if ((uint)(anyOf.Length - 1) <= 2) return FindPinned(anyOf[0], anyOf[anyOf.Length >> 1], anyOf[anyOf.Length - 1], 0);
#else
            if (DictionaryHashing.SpanSearchesAnyFaster(_length, anyOf.Length)) return IndexOfAnySpan(anyOf);
#endif
            int found = _value!.IndexOfAny(anyOf, _start, _length);
            return found < 0 ? -1 : found - _start;
        }
#endif
        return SearchHelpers.IndexOfAny(AsSpan(), anyOf);
    }

    /// <summary>Returns the index of the first occurrence of any character in <paramref name="anyOf"/> at or after <paramref name="startIndex"/>, or -1.</summary>
    public int IndexOfAny(char[] anyOf, int startIndex) => IndexOfAny(anyOf, startIndex, _length - startIndex);

    /// <summary>Returns the index of the first occurrence of any character in <paramref name="anyOf"/> within <c>[startIndex, startIndex + count)</c>, or -1.</summary>
    public int IndexOfAny(char[] anyOf, int startIndex, int count)
    {
        if (anyOf is null) ThrowHelper.ThrowArgumentNull(nameof(anyOf));
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)count > (uint)(_length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
#if NET6_0_OR_GREATER
        int result = SearchHelpers.IndexOfAny(AsSpan().Slice(startIndex, count), anyOf);
#else
        // .NET Framework: the range as a view, whose search reads the string and not a portable span.
        int result = SliceUnchecked(startIndex, count).IndexOfAny(anyOf);
#endif
        return result < 0 ? result : result + startIndex;
    }

    #endregion

    #region IndexOf (string)

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> using culture-sensitive rules, like <see cref="string.IndexOf(string)"/>.</summary>
    public int IndexOf(Stringlet value) => IndexOf(value, StringComparison.CurrentCulture);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> at or after <paramref name="startIndex"/> (culture-sensitive).</summary>
    public int IndexOf(Stringlet value, int startIndex) => IndexOf(value, startIndex, StringComparison.CurrentCulture);

    /// <summary>Returns the index of the first occurrence of <paramref name="value"/> within <c>[startIndex, startIndex + count)</c> (culture-sensitive).</summary>
#if NET6_0_OR_GREATER
    public int IndexOf(Stringlet value, int startIndex, int count) =>
        IndexOf(value, startIndex, count, StringComparison.CurrentCulture);
#else
    public int IndexOf(Stringlet value, int startIndex, int count) =>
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
#if NET8_0_OR_GREATER
            if (comparisonType == StringComparison.OrdinalIgnoreCase) return TextSearch.IndexOfIgnoreCase(AsSpan(), value.AsSpan());
#else
            if (comparisonType == StringComparison.OrdinalIgnoreCase) return AsSpan().IndexOf(value.AsSpan(), StringComparison.OrdinalIgnoreCase);
#endif
        }
        return IndexOf(value, 0, _length, comparisonType);
    }
#else
    public int IndexOf(Stringlet value, StringComparison comparisonType) =>
        comparisonType == StringComparison.OrdinalIgnoreCase && _length != 0 && value._length != 0
            ? IndexOfIgnoreCaseInRange(value, 0, _length)
            : IndexOf(value, 0, _length, comparisonType);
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
#if NET6_0_OR_GREATER
        ReadOnlySpan<char> source = AsSpan().Slice(startIndex, count);
        int result = comparisonType == StringComparison.Ordinal
            ? source.IndexOf(value.AsSpan())
            : source.IndexOf(value.AsSpan(), comparisonType);
        return result >= 0 ? result + startIndex : result;
#else
        if (comparisonType == StringComparison.Ordinal) return IndexOfOrdinalInRange(value, startIndex, count);
        // An empty range or an empty value: the answer is the runtime's (see the file header).
        if (count == 0 || value._length == 0) return ToString().IndexOf(value.ToString(), startIndex, count, comparisonType);
        if (comparisonType == StringComparison.OrdinalIgnoreCase) return IndexOfIgnoreCaseInRange(value, startIndex, count);
        return IndexOfInRange(value.ToString(), startIndex, count, comparisonType);
#endif
    }

    #endregion

#if NETCOREAPP3_0_OR_GREATER
    #region Rune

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

    #endregion
#endif

    #region Helpers, also for LastIndexOf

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
        if (count == 0) return ci.IndexOf(string.Empty, value, options) < 0 ? -1 : startIndex;
        int result = ci.IndexOf(_value!, value, _start + startIndex, count, options);
        if (result >= 0) result -= _start + startIndex;
#endif
        return result >= 0 ? result + startIndex : result;
    }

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

    private static bool IsAsciiLetter(char c) => (uint)((c | 0x20) - 'a') <= 'z' - 'a';

    #endregion
}
