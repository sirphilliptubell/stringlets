#if !NET6_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // The span path out of line, so the short-view path in IndexOf(char) stays small on .NET Framework, whose JIT
    // otherwise slows the whole method down (measured: IndexOf on 8 characters, 12.8 ns inline against 7.4 ns out of line).
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int IndexOfSpan(char value) => AsSpan().IndexOf(value);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private int IndexOfAnySpan(char[] anyOf) => SearchHelpers.IndexOfAny(AsSpan(), anyOf);

    /// <summary>Ordinal, for any range of this view and any <paramref name="value"/> but the null state.</summary>
    private int IndexOfOrdinalInRange(in Stringlet value, int startIndex, int count)
    {
        if (value._length == 0) return startIndex;
        if (value._length > count) return -1;
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        int found = DictionaryHashing.RuntimeHashes ? IndexOfSpans(value, startIndex, count) : SliceUnchecked(startIndex, count).FindPinned(value, 0);
#else
        int found = IndexOfSpans(value, startIndex, count);
#endif
        return found < 0 ? -1 : found + startIndex;
    }

    // Out of line, so the searches that don't use spans have no span locals for .NET Framework to clear.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private int IndexOfSpans(in Stringlet value, int startIndex, int count) => AsSpan(startIndex, count).IndexOf(value.AsSpan());

    /// <summary>
    /// Ignoring case, for a range and a <paramref name="value"/> that aren't empty: a search of our own while the text is ASCII,
    /// and string's otherwise.
    /// </summary>
    private int IndexOfIgnoreCaseInRange(in Stringlet value, int startIndex, int count)
    {
        if (TryIndexOfAsciiIgnoreCase(value, startIndex, count, out int found)) return found;
        return IndexOfInRange(value.ToString(), startIndex, count, StringComparison.OrdinalIgnoreCase);
    }

    private bool TryIndexOfAsciiIgnoreCase(in Stringlet value, int startIndex, int count, out int index)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes) return TryIndexOfAsciiIgnoreCaseFramework(value, startIndex, count, out index);
#endif
        return TryIndexOfSpans(value, startIndex, count, out index);
    }

    // Out of line, so the searches by culture have no span locals for .NET Framework to clear.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryIndexOfSpans(in Stringlet value, int startIndex, int count, out int index)
    {
        if (!AsciiIgnoreCase.TryIndexOf(AsSpan(startIndex, count), value.AsSpan(), out index)) return false;
        if (index >= 0) index += startIndex;
        return true;
    }

    /// <summary>
    /// string's own search over a range of this view, without copying the view: string takes the range too, and checks it.
    /// For a range and a <paramref name="value"/> that aren't empty; the runtimes differ on the rest.
    /// </summary>
    private int IndexOfInRange(string value, int startIndex, int count, StringComparison comparisonType)
    {
        int found = _value!.IndexOf(value, _start + startIndex, count, comparisonType);
        return found < 0 ? -1 : found - _start;
    }
}
#endif
