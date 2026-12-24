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
// On netstandard2.0, culture-sensitive work on a partial view materializes a string so results match the running
// runtime's string implementation exactly. OrdinalIgnoreCase work is done in place when the text it needs is ASCII, on
// which every runtime agrees (Internal/AsciiIgnoreCase), and materializes otherwise. Ordinal work never allocates, except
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
            if (_length >= DictionaryHashing.AnySearchCutoff) return IndexOfAnySpan(anyOf);
            if (_length == 0) return -1;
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
        int result = ci.IndexOf(ToString(startIndex, count), value, options);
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

    private static bool IsAsciiLetter(char c) => (uint)((c | 0x20) - 'a') <= 'z' - 'a';

    #endregion
}
