using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Casing by the simple, length-preserving rules of ordinal comparisons.
public readonly partial struct Stringlet
{
    /// <summary>
    /// Returns this view converted to uppercase using the simple, length-preserving casing rules of
    /// <see cref="StringComparison.OrdinalIgnoreCase"/>, like <c>string.ToUpperOrdinal()</c> on .NET 11.
    /// </summary>
#if NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet ToUpperOrdinal() => _length <= ShortOrdinalCasing ? ChangeCaseOrdinalShort(toUpper: true) : ChangeCaseOrdinal(toUpper: true);
#else
    public Stringlet ToUpperOrdinal() => ChangeCaseOrdinal(toUpper: true);
#endif

    /// <summary>Returns this view converted to lowercase using simple, length-preserving ordinal casing rules, like <c>string.ToLowerOrdinal()</c> on .NET 11.</summary>
#if NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet ToLowerOrdinal() => _length <= ShortOrdinalCasing ? ChangeCaseOrdinalShort(toUpper: false) : ChangeCaseOrdinal(toUpper: false);
#else
    public Stringlet ToLowerOrdinal() => ChangeCaseOrdinal(toUpper: false);
#endif

#if NET10_0_OR_GREATER
    // Up to this length, ordinal casing checks and converts ASCII text four characters at a time in one inline loop,
    // instead of a scan per character and StringFactory.Create's state. (On .NET 8 the longer lengths got slower.)
    private const int ShortOrdinalCasing = 32;
#endif

    private Stringlet ChangeCaseOrdinal(bool toUpper)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: read the string itself, four characters at a time (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return ChangeCaseOrdinalFramework(toUpper);
#endif
        ReadOnlySpan<char> source = AsSpan();
        int consumed = 0;
        while (consumed < source.Length)
        {
            char c = source[consumed];
            if (c >= 0x80 || (toUpper ? (uint)(c - 'a') <= 'z' - 'a' : (uint)(c - 'A') <= 'Z' - 'A')) break;
            consumed++;
        }
        if (consumed == source.Length) return this;

        string result = StringFactory.Create(_length, (this, consumed, toUpper), static (destination, state) =>
        {
            ReadOnlySpan<char> src = state.Item1.AsSpan();
            src.Slice(0, state.consumed).CopyTo(destination);
            OrdinalCasing.Change(src.Slice(state.consumed), destination.Slice(state.consumed), state.toUpper);
        });
        return new Stringlet(result);
    }
}
