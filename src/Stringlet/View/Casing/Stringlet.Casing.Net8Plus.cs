#if NET8_0_OR_GREATER
using System;
using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>This view converted to the other case by <paramref name="culture"/>, known to differ from it.</summary>
    private Stringlet CaseConverted(CultureInfo culture, bool toUpper) =>
        new(string.Create(_length, (view: this, culture, toUpper), static (destination, state) =>
        {
            ReadOnlySpan<char> source = state.view.AsSpan();
            if (CultureCasing.For(state.culture) is { } tables)
            {
                // ASCII letters as usual: convert the ASCII run in one vectorized pass, and the rest, from the first other
                // character, by the culture's tables.
                OperationStatus status = state.toUpper
                    ? System.Text.Ascii.ToUpper(source, destination, out int done)
                    : System.Text.Ascii.ToLower(source, destination, out done);
                if (status != OperationStatus.Done) tables.Convert(source.Slice(done), destination.Slice(done), state.toUpper);
                return;
            }
            if (state.toUpper) source.ToUpper(destination, state.culture);
            else source.ToLower(destination, state.culture);
        }));

    private const ulong AsciiLanes = 0xFF80_FF80_FF80_FF80;
    private const ulong LaneHighBits = 0x0080_0080_0080_0080;

    /// <summary>0x20 in each of the four characters of <paramref name="chars"/> (all ASCII) from <paramref name="first"/>
    /// up to, not including, <paramref name="end"/>: the bit that switches an ASCII letter's case.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong CaseBits(ulong chars, ulong first, ulong end) =>
        (((chars + LaneHighBits - first) ^ (chars + LaneHighBits - end)) & LaneHighBits) >> 2;
}
#endif
