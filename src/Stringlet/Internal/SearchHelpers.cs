using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

internal static class SearchHelpers
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int IndexOfAny(ReadOnlySpan<char> span, ReadOnlySpan<char> anyOf) => anyOf.Length switch
    {
        0 => -1,
        1 => span.IndexOf(anyOf[0]),
        2 => span.IndexOfAny(anyOf[0], anyOf[1]),
        3 => span.IndexOfAny(anyOf[0], anyOf[1], anyOf[2]),
        _ => span.IndexOfAny(anyOf),
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int LastIndexOfAny(ReadOnlySpan<char> span, ReadOnlySpan<char> anyOf) => anyOf.Length switch
    {
        0 => -1,
        1 => span.LastIndexOf(anyOf[0]),
        2 => span.LastIndexOfAny(anyOf[0], anyOf[1]),
        3 => span.LastIndexOfAny(anyOf[0], anyOf[1], anyOf[2]),
        _ => span.LastIndexOfAny(anyOf),
    };
}
