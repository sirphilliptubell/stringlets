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
}
#endif
