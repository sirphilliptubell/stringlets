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
#if !NET10_0_OR_GREATER
            if (ReferenceEquals(state.culture, CultureInfo.InvariantCulture))
            {
                // Invariant casing maps ASCII to ASCII: convert the ASCII run in one vectorized pass, and the rest, from
                // the first other character, by the culture. (.NET 10's own conversion is as fast.)
                OperationStatus status = state.toUpper
                    ? System.Text.Ascii.ToUpper(source, destination, out int done)
                    : System.Text.Ascii.ToLower(source, destination, out done);
                if (status == OperationStatus.Done) return;
                source = source.Slice(done);
                destination = destination.Slice(done);
                // Latin-1 and ASCII from here by table and bit, up to the first later character.
                int k = CaseLatin1Invariant(source, destination, state.toUpper);
                if (k == source.Length) return;
                source = source.Slice(k);
                destination = destination.Slice(k);
            }
#endif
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
