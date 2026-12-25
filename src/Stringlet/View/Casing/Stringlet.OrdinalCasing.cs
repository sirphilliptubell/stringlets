using System;
using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
using System.Runtime.Intrinsics;
#endif

namespace Stringlets;

// Casing by the simple, length-preserving rules of ordinal comparisons.
public readonly partial struct Stringlet
{
    /// <summary>
    /// Returns this view converted to uppercase using the simple, length-preserving casing rules of
    /// <see cref="StringComparison.OrdinalIgnoreCase"/>, like <c>string.ToUpperOrdinal()</c> on .NET 11.
    /// </summary>
#if NET8_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet ToUpperOrdinal() => _length < Vector128<ushort>.Count ? ChangeCaseOrdinalShort(toUpper: true) : ChangeCaseOrdinal(toUpper: true);
#else
    public Stringlet ToUpperOrdinal() => ChangeCaseOrdinal(toUpper: true);
#endif

    /// <summary>Returns this view converted to lowercase using simple, length-preserving ordinal casing rules, like <c>string.ToLowerOrdinal()</c> on .NET 11.</summary>
#if NET8_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet ToLowerOrdinal() => _length < Vector128<ushort>.Count ? ChangeCaseOrdinalShort(toUpper: false) : ChangeCaseOrdinal(toUpper: false);
#else
    public Stringlet ToLowerOrdinal() => ChangeCaseOrdinal(toUpper: false);
#endif

#if !NET8_0_OR_GREATER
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
#endif
}
