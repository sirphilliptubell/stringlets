#if !NET6_0_OR_GREATER
using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // CompareInfo has no span overloads here, but it compares ranges of two strings, which is what two views are, so
    // nothing is copied. It checks each range against its string, and orders null first.

    private static int CompareRanges(in Stringlet a, in Stringlet b, StringComparison comparisonType)
    {
        // Two whole strings, or two empty views: string's own comparison is a few nanoseconds faster, and answers at once
        // when both are the same string.
        if (a._value is { } textA && b._value is { } textB)
        {
            if ((a._length | b._length) == 0) return string.Compare(string.Empty, string.Empty, comparisonType);
            if (a._length == textA.Length && b._length == textB.Length) return string.Compare(textA, textB, comparisonType);
        }
        switch (comparisonType)
        {
            case StringComparison.CurrentCulture:
            case StringComparison.CurrentCultureIgnoreCase:
                return CompareRanges(CultureInfo.CurrentCulture.CompareInfo, a, b, CaseOptions(comparisonType));
            case StringComparison.InvariantCulture:
            case StringComparison.InvariantCultureIgnoreCase:
                return CompareRanges(CultureInfo.InvariantCulture.CompareInfo, a, b, CaseOptions(comparisonType));
            case StringComparison.OrdinalIgnoreCase:
                return CultureInfo.InvariantCulture.CompareInfo.Compare(a._value, a._start, a._length, b._value, b._start, b._length, CompareOptions.OrdinalIgnoreCase);
            default:
                ThrowHelper.ThrowStringComparison();
                return 0;
        }
    }

    /// <summary>Compares two views that aren't null as <c>CompareInfo.Compare(string, string, CompareOptions)</c> does.</summary>
    private static int CompareRanges(CompareInfo compareInfo, in Stringlet a, in Stringlet b, CompareOptions options) => options switch
    {
        // .NET Framework compares ordinal ranges of length 0 in its own way, so these go to the members that don't.
        CompareOptions.Ordinal => CompareOrdinal(a, b),
        CompareOptions.OrdinalIgnoreCase => Compare(a, b, StringComparison.OrdinalIgnoreCase),
        _ => compareInfo.Compare(a._value, a._start, a._length, b._value, b._start, b._length, options),
    };

    // Out of line, so the caller has no copies of views to make or clear.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int CompareOrdinalRanges(in Stringlet strA, int indexA, in Stringlet strB, int indexB, int length)
    {
        if (HasTextToCompare(strA, indexA, strB, indexB, length))
        {
            return CompareOrdinal(strA.FromAtMost(indexA, length), strB.FromAtMost(indexB, length));
        }
        // .NET Framework's native implementation has quirks (e.g. non-zero results for length 0); defer to the running runtime.
        return string.CompareOrdinal(strA.ToString(), indexA, strB.ToString(), indexB, length);
    }

    /// <summary>Whether both indexes are inside their views and <paramref name="length"/> isn't 0 or negative.</summary>
    private static bool HasTextToCompare(in Stringlet a, int indexA, in Stringlet b, int indexB, int length) =>
        length > 0 && (uint)indexA < (uint)a._length && (uint)indexB < (uint)b._length;

    /// <summary>At most <paramref name="length"/> characters from <paramref name="index"/>, which is inside this view.</summary>
    private Stringlet FromAtMost(int index, int length) => CreateUnchecked(_value, _start + index, Math.Min(length, _length - index));
}
#endif
