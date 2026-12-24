#if !NET6_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int LastIndexOfSpan(char value) => AsSpan().LastIndexOf(value);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private int LastIndexOfAnySpan(char[] anyOf) => SearchHelpers.LastIndexOfAny(AsSpan(), anyOf);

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
}
#endif
