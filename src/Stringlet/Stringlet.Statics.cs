using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Static members mirroring System.String's, so that `string.Create(...)` still compiles after replacing the `string`
// keyword with `Stringlet`.
public readonly partial struct Stringlet
{
    #region Create

#if NET6_0_OR_GREATER
    /// <summary>Creates a new view of <paramref name="length"/> characters, filled by <paramref name="action"/>, like <see cref="string.Create{TState}(int, TState, System.Buffers.SpanAction{char, TState})"/>.</summary>
    public static Stringlet Create<TState>(int length, TState state, System.Buffers.SpanAction<char, TState> action)
#if NET9_0_OR_GREATER
        where TState : allows ref struct
#endif
        => new(string.Create(length, state, action));

    /// <summary>Creates a new view from an interpolated string formatted with <paramref name="provider"/>.</summary>
    public static Stringlet Create(IFormatProvider? provider, [InterpolatedStringHandlerArgument(nameof(provider))] ref DefaultInterpolatedStringHandler handler) =>
        new(string.Create(provider, ref handler));

    /// <summary>Creates a new view from an interpolated string formatted with <paramref name="provider"/>, using <paramref name="initialBuffer"/> as scratch space.</summary>
    public static Stringlet Create(IFormatProvider? provider, Span<char> initialBuffer, [InterpolatedStringHandlerArgument(nameof(provider), nameof(initialBuffer))] ref DefaultInterpolatedStringHandler handler) =>
        new(string.Create(provider, initialBuffer, ref handler));
#endif

    #endregion
}
