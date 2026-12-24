#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // Whether the characters at `offset` equal `value`, which the caller knows to fit there.

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool RangeEquals(int offset, in Stringlet value) =>
        value._length == 0 || EqualsPinned(_value!, _start + offset, value._value!, value._start, value._length);

    /// <summary>Ignoring case; text that is not ASCII is compared in place too, without copying either view to a string.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool RangeEqualsIgnoreCase(int offset, in Stringlet value) =>
        value._length == 0 || EqualsCore(SliceUnchecked(offset, value._length), value, StringComparison.OrdinalIgnoreCase);
}
#endif
