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
