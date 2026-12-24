using System;
using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Stringlets;

// Casing by culture, by the invariant culture, and as a Casing value says.
public readonly partial struct Stringlet
{
    /// <summary>Returns the view converted to lowercase using the current culture. Returns this view when nothing changes.</summary>
    public Stringlet ToLower() => ToLower(null);

    /// <summary>Returns the view converted to lowercase using <paramref name="culture"/> (current culture when null). Returns this view when nothing changes.</summary>
    public Stringlet ToLower(CultureInfo? culture) => ChangeCase(culture ?? CultureInfo.CurrentCulture, toUpper: false);

    /// <summary>Returns the view converted to lowercase using the invariant culture. Returns this view when nothing changes.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    public Stringlet ToLowerInvariant() =>
        _length <= ShortInvariantCasing ? ChangeCaseInvariantShort(toUpper: false) : ChangeCase(CultureInfo.InvariantCulture, toUpper: false);
#else
    public Stringlet ToLowerInvariant() => ChangeCase(CultureInfo.InvariantCulture, toUpper: false);
#endif

    /// <summary>Returns the view converted to uppercase using the current culture. Returns this view when nothing changes.</summary>
    public Stringlet ToUpper() => ToUpper(null);

    /// <summary>Returns the view converted to uppercase using <paramref name="culture"/> (current culture when null). Returns this view when nothing changes.</summary>
    public Stringlet ToUpper(CultureInfo? culture) => ChangeCase(culture ?? CultureInfo.CurrentCulture, toUpper: true);

    /// <summary>Returns the view converted to uppercase using the invariant culture. Returns this view when nothing changes.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    public Stringlet ToUpperInvariant() =>
        _length <= ShortInvariantCasing ? ChangeCaseInvariantShort(toUpper: true) : ChangeCase(CultureInfo.InvariantCulture, toUpper: true);
#else
    public Stringlet ToUpperInvariant() => ChangeCase(CultureInfo.InvariantCulture, toUpper: true);
#endif

#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    // Up to this length, invariant casing on .NET 8 checks and converts ASCII text four characters at a time in one
    // inline loop, instead of a search call, string.Create's state and the Ascii conversion's entry.
    private const int ShortInvariantCasing = 32;
#endif

    private Stringlet ChangeCase(CultureInfo culture, bool toUpper)
    {
        if (_length == 0) return this;
#if NET6_0_OR_GREATER
        // Convert into a scratch buffer and compare, then copy once: for culture casing this beats finding the first
        // change and writing the result directly (measured in perf-parity-round-1: 31 ns against 51 ns at 8 characters
        // on .NET 10, level at 256).
        ReadOnlySpan<char> src = AsSpan();
#if NET8_0_OR_GREATER
        // An ASCII letter of the other case changes in every culture (the Turkish mappings of I and i included). Text
        // that holds one changes, whatever else it holds: convert straight into the result, without the scratch
        // buffer, its comparison and its copy. ASCII text without one is unchanged.
        // The first character first: text that starts with a letter to change (the usual shape) skips the search call.
        char head = src[0];
        if (toUpper ? (uint)(head - 'a') <= 'z' - 'a' || src.ContainsAnyInRange('a', 'z')
                    : (uint)(head - 'A') <= 'Z' - 'A' || src.ContainsAnyInRange('A', 'Z'))
        {
            return CaseConverted(culture, toUpper);
        }
        if (System.Text.Ascii.IsValid(src)) return this;
#endif
        char[]? rented = null;
        Span<char> buffer = _length <= StringFactory.StackLimit
            ? stackalloc char[StringFactory.StackLimit]
            : (rented = ArrayPool<char>.Shared.Rent(_length));
        buffer = buffer.Slice(0, _length);
        try
        {
            if (toUpper) src.ToUpper(buffer, culture);
            else src.ToLower(buffer, culture);
            return buffer.SequenceEqual(src) ? this : new Stringlet(new string(buffer));
        }
        finally
        {
            if (rented is not null) ArrayPool<char>.Shared.Return(rented);
        }
#else
#if STRINGLET_UNSAFE
        // .NET Framework: invariant casing converts from the string itself, ASCII and Latin-1 without a TextInfo call (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes && ReferenceEquals(culture, CultureInfo.InvariantCulture))
        {
            Casing casing = toUpper ? Casing.UpperInvariant : Casing.LowerInvariant;
            int first = CasingCore.IndexOfFirstChange(_value!, _start, _length, casing, culture);
            if (first < 0) return this;
            string? cased = CaseAsciiFramework(first, toUpper, requireAscii: true) ?? CaseLatinInvariantFramework(first, toUpper, culture);
            if (cased is not null) return new Stringlet(cased);
        }
#endif
        string source = ToString();
        string converted = toUpper ? culture.TextInfo.ToUpper(source) : culture.TextInfo.ToLower(source);
        return ReferenceEquals(converted, source) || string.Equals(converted, source, StringComparison.Ordinal) ? this : new Stringlet(converted);
#endif
    }

    /// <summary>
    /// Returns the characters of this view as a string, converted as <paramref name="casing"/> specifies, allocating at
    /// most one string. Returns <see cref="OriginalString"/> itself, without allocating, when this view covers the whole
    /// string and the conversion changes nothing. Returns <see cref="string.Empty"/> for the null state.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public string ToString(Casing casing)
    {
        CasingCore.Validate(casing);
        if (casing == Casing.Unchanged || _length == 0) return ToString();
        CultureInfo? culture = CasingCore.CultureOf(casing);
#if NET6_0_OR_GREATER
        int first = CasingCore.IndexOfFirstChange(AsSpan(), casing, culture);
#else
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        int first = DictionaryHashing.RuntimeHashes
            ? CasingCore.IndexOfFirstChange(AsSpan(), casing, culture)
            : CasingCore.IndexOfFirstChange(_value!, _start, _length, casing, culture);
#endif
        if (first < 0) return ToString();
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: invariant casing of ASCII text, and ASCII casing, flip bits in place of a TextInfo call per
        // character (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes && casing is not (Casing.Upper or Casing.Lower))
        {
            string? cased = CaseAsciiFramework(first, casing is Casing.UpperInvariant or Casing.UpperAscii, requireAscii: culture is not null);
            if (cased is not null) return cased;
        }
#endif
#if NET6_0_OR_GREATER
        return string.Create(_length, (view: this, first, casing, culture), static (destination, state) =>
            state.view.FillCased(destination, state.first, state.casing, state.culture));
#else
        string result = new('\0', _length);
        FillCased(MemoryMarshal.AsMemory(result.AsMemory()).Span, first, casing, culture);
        return result;
#endif
    }

    private void FillCased(Span<char> destination, int first, Casing casing, CultureInfo? culture)
    {
        ReadOnlySpan<char> source = AsSpan();
        source.Slice(0, first).CopyTo(destination);
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            CasingCore.Convert(_value!, _start + first, _length - first, destination.Slice(first), casing, culture);
            return;
        }
#endif
        CasingCore.Convert(source.Slice(first), destination.Slice(first), casing, culture);
    }

    /// <summary>Copies the characters of this view into <paramref name="destination"/>, converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short.</exception>
    public void CopyTo(Span<char> destination, Casing casing)
    {
        CasingCore.Validate(casing);
        if ((uint)_length > (uint)destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        CasingCore.Convert(AsSpan(), destination, casing, CasingCore.CultureOf(casing));
    }

    /// <summary>
    /// Copies the characters of this view into <paramref name="destination"/>, converted as <paramref name="casing"/>
    /// specifies, if it is long enough; otherwise returns false and leaves it unchanged.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public bool TryCopyTo(Span<char> destination, Casing casing)
    {
        CasingCore.Validate(casing);
        if ((uint)_length > (uint)destination.Length) return false;
        CasingCore.Convert(AsSpan(), destination, casing, CasingCore.CultureOf(casing));
        return true;
    }

#if (NET8_0_OR_GREATER && !NET10_0_OR_GREATER) || (STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    /// <summary>
    /// The invariant culture's upper and lower case of U+0080 to U+00FF, taken from the runtime's own conversion once, so
    /// they follow its globalization mode (ICU, NLS or invariant). Invariant casing maps each of these characters alone,
    /// whatever surrounds it.
    /// </summary>
    private static class LatinInvariantCasing
    {
        public static readonly char[] Upper = Create(toUpper: true);
        public static readonly char[] Lower = Create(toUpper: false);

        private static char[] Create(bool toUpper)
        {
            var source = new char[0x80];
            for (int k = 0; k < source.Length; k++) source[k] = (char)(0x80 + k);
            var cased = new char[0x80];
            ReadOnlySpan<char> range = source;
            if (toUpper) range.ToUpperInvariant(cased);
            else range.ToLowerInvariant(cased);
            return cased;
        }
    }
#endif
}
