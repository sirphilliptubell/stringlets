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
    /// with any comparison. The answer is then the last match lying entirely in <c>[startIndex - count + 1, startIndex]</c>.
    /// Ordinal searches, and searches ignoring case in ASCII text, run here; others are string's own, over the same range
    /// of the view's string, so the view isn't copied. Returns
    /// <see langword="false"/> for anything else, which the caller passes to the running runtime unchanged.
    /// </summary>
    private bool TryLastIndexOfInPlace(in Stringlet value, int startIndex, int count, StringComparison comparisonType, out int result)
    {
        result = -1;
        if (value._value is null || value._length == 0 || _length == 0) return false;
        if ((uint)startIndex >= (uint)_length || count <= 0 || count > startIndex + 1) return false;
        if ((uint)comparisonType > (uint)StringComparison.OrdinalIgnoreCase) return false;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (comparisonType == StringComparison.OrdinalIgnoreCase)
        {
            if (TryLastIndexOfIgnoreCaseFramework(value, startIndex - count + 1, count, out result)) return true;
            result = LastIndexOfInRange(value.ToString(), startIndex, count, comparisonType);
            return true;
        }
#endif
        if (comparisonType < StringComparison.Ordinal || !TryLastIndexOfSpans(value, startIndex, count, comparisonType, out result))
        {
            result = LastIndexOfInRange(value.ToString(), startIndex, count, comparisonType);
        }
        return true;
    }

    // Out of line, so the searches by culture have no span locals for .NET Framework to clear.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryLastIndexOfSpans(in Stringlet value, int startIndex, int count, StringComparison comparisonType, out int result)
    {
        int regionStart = startIndex - count + 1;
        ReadOnlySpan<char> region = AsSpan(regionStart, count);
        if (comparisonType == StringComparison.Ordinal)
        {
            result = region.LastIndexOf(value.AsSpan());
        }
        else if (!AsciiIgnoreCase.TryLastIndexOf(region, value.AsSpan(), out result))
        {
            return false;
        }
        if (result >= 0) result += regionStart;
        return true;
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>
    /// Text shorter than this is searched by <see cref="LastIndexOfShort"/>. In longer text the span's vectorized <c>LastIndexOf</c> wins
    /// when one character is missing or only at the start, from 25 to 37 characters depending on where the runtime places the loop in
    /// memory. A match near the end is found faster by the loop at any length.
    /// </summary>
    private const int LastIndexOfScan = 30;

    /// <summary>The last occurrence of a <paramref name="value"/> that isn't empty, compared ordinally.</summary>
    private unsafe int LastIndexOfShort(in Stringlet value)
    {
        // Locals, so what is read is what was checked, even when a view is torn.
        string? text = _value;
        string separator = value._value!;
        int start = _start, valueStart = value._start, valueLength = value._length, i = _length - valueLength;
        if (i < 0) return -1;
        CheckRange(text!, start, i + valueLength);
        CheckRange(separator, valueStart, valueLength);
        fixed (char* p = text)
        fixed (char* q = separator)
        {
            char* s = p + start, t = q + valueStart;
            char first = *t;
            for (; i >= 0; i--)
            {
                if (s[i] == first && SameChars(s + i, t, valueLength)) break;
            }
        }
        return i;
    }
#endif

    /// <summary>As <see cref="IndexOfInRange"/>, backward from <paramref name="startIndex"/>.</summary>
    private int LastIndexOfInRange(string value, int startIndex, int count, StringComparison comparisonType)
    {
        int found = _value!.LastIndexOf(value, _start + startIndex, count, comparisonType);
        return found < 0 ? -1 : found - _start;
    }
}
#endif
