using System;
using System.Globalization;
using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
using System.Buffers;
using System.Text;
#endif

namespace Stringlets;

/// <summary>
/// Case conversion shared by <see cref="Stringlet"/> and the builders: find the first character a <see cref="Casing"/>
/// changes, and convert a span into a destination in one pass. Results match the BCL's string methods.
/// </summary>
internal static class CasingCore
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Validate(Casing casing)
    {
        if ((uint)casing > (uint)Casing.LowerAscii) ThrowHelper.ThrowArgumentOutOfRange(nameof(casing));
    }

    /// <summary>The culture a culture-based casing uses, read now; null for <see cref="Casing.Unchanged"/> and the ASCII values.</summary>
    public static CultureInfo? CultureOf(Casing casing) => casing switch
    {
        Casing.Upper or Casing.Lower => CultureInfo.CurrentCulture,
        Casing.UpperInvariant or Casing.LowerInvariant => CultureInfo.InvariantCulture,
        _ => null,
    };

    private static bool IsUpper(Casing casing) => casing is Casing.Upper or Casing.UpperInvariant or Casing.UpperAscii;

    /// <summary>
    /// Returns the index of the first character that <paramref name="casing"/> may change, or -1 when the text is
    /// already in that case. Characters before the returned index are guaranteed unchanged, and none is a surrogate.
    /// </summary>
    public static int IndexOfFirstChange(ReadOnlySpan<char> source, Casing casing, CultureInfo? culture)
    {
        if (casing == Casing.Unchanged) return -1;
        bool upper = IsUpper(casing);
        char lo = upper ? 'a' : 'A', hi = upper ? 'z' : 'Z';
        if (culture is null) return IndexOfInRange(source, lo, hi);

        // In every culture, ASCII characters other than the letters of the opposite case map to themselves.
        TextInfo textInfo = culture.TextInfo;
#if NET8_0_OR_GREATER
        SearchValues<char> stable = upper ? StableUnderUpper : StableUnderLower;
        int i = 0;
        while (true)
        {
            int next = source.Slice(i).IndexOfAnyExcept(stable);
            if (next < 0) return -1;
            i += next;
            char c = source[i];
            if (c <= '\x7F' || char.IsSurrogate(c) || (upper ? textInfo.ToUpper(c) : textInfo.ToLower(c)) != c) return i;
            i++;
        }
#else
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c <= '\x7F')
            {
                if ((uint)(c - lo) <= (uint)(hi - lo)) return i;
            }
            else if (char.IsSurrogate(c) || (upper ? textInfo.ToUpper(c) : textInfo.ToLower(c)) != c)
            {
                return i;
            }
        }
        return -1;
#endif
    }

#if NET8_0_OR_GREATER
    private const int LongCasing = 16;

    /// <summary>ASCII characters no culture's uppercasing changes: everything but a–z.</summary>
    private static readonly SearchValues<char> StableUnderUpper = SearchValues.Create(AsciiExcept('a', 'z'));

    /// <summary>ASCII characters no culture's lowercasing changes: everything but A–Z.</summary>
    private static readonly SearchValues<char> StableUnderLower = SearchValues.Create(AsciiExcept('A', 'Z'));

    private static string AsciiExcept(char lo, char hi)
    {
        var chars = new char[128 - (hi - lo + 1)];
        int n = 0;
        for (char c = '\0'; c <= '\x7F'; c++)
        {
            if (c < lo || c > hi) chars[n++] = c;
        }
        return new string(chars);
    }
#endif

    /// <summary>
    /// Writes <paramref name="source"/> converted as <paramref name="casing"/> specifies to the start of
    /// <paramref name="destination"/>, which must be at least as long and must not overlap it.
    /// <paramref name="culture"/> must be <see cref="CultureOf"/> of <paramref name="casing"/>.
    /// </summary>
    public static void Convert(ReadOnlySpan<char> source, Span<char> destination, Casing casing, CultureInfo? culture)
    {
        if (casing == Casing.Unchanged)
        {
            source.CopyTo(destination);
            return;
        }
        bool upper = IsUpper(casing);
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            if (culture is null)
            {
                CultureCasing.ConvertAscii(source, destination, upper);
                return;
            }
            if (CultureCasing.For(culture.TextInfo) is { } tables && tables.TryConvert(source, destination, upper)) return;
        }
#endif
        if (culture is null)
        {
            ConvertAscii(source, destination, upper);
            return;
        }
#if NET8_0_OR_GREATER
        if (CultureCasing.For(culture) is { } tables)
        {
            // Longer text: the ASCII run it starts with in one pass, which the tables' conversion would do in two.
            int done = 0;
            if (source.Length >= LongCasing
                && (upper ? System.Text.Ascii.ToUpper(source, destination, out done) : System.Text.Ascii.ToLower(source, destination, out done)) == System.Buffers.OperationStatus.Done)
            {
                return;
            }
            tables.Convert(source.Slice(done), destination.Slice(done), upper);
            return;
        }
#endif
#if NET6_0_OR_GREATER
        if (ReferenceEquals(culture, CultureInfo.InvariantCulture))
        {
            if (upper) source.ToUpperInvariant(destination);
            else source.ToLowerInvariant(destination);
        }
        else if (upper) source.ToUpper(destination, culture);
        else source.ToLower(destination, culture);
#else
        TextInfo textInfo = culture.TextInfo;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (char.IsSurrogate(c))
            {
                // Supplementary-plane letters (e.g. Deseret) case-map as pairs: let the runtime's string casing handle
                // the rest so results match string.ToUpper/ToLower on every runtime.
                string rest = source.Slice(i).ToString();
                (upper ? textInfo.ToUpper(rest) : textInfo.ToLower(rest)).AsSpan().CopyTo(destination.Slice(i));
                return;
            }
            destination[i] = upper ? textInfo.ToUpper(c) : textInfo.ToLower(c);
        }
#endif
    }

#if !NET6_0_OR_GREATER
    // ---- String paths (change netframework-fast-path) ----
    // On .NET Framework, reading a view's string through the string indexer costs about half a portable span read.
    // These return what the span versions return for value[start..start+length].

    /// <summary><see cref="IndexOfFirstChange(ReadOnlySpan{char}, Casing, CultureInfo?)"/> over a window of a string.</summary>
    public static int IndexOfFirstChange(string value, int start, int length, Casing casing, CultureInfo? culture)
    {
        if (casing == Casing.Unchanged) return -1;
        bool upper = IsUpper(casing);
        char lo = upper ? 'a' : 'A', hi = upper ? 'z' : 'Z';
        TextInfo? textInfo = culture?.TextInfo;
        for (int i = 0; i < length; i++)
        {
            char c = value[start + i];
            if (c <= '\x7F')
            {
                if ((uint)(c - lo) <= (uint)(hi - lo)) return i;
            }
            else if (textInfo is not null && (char.IsSurrogate(c) || (upper ? textInfo.ToUpper(c) : textInfo.ToLower(c)) != c))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary><see cref="Convert(ReadOnlySpan{char}, Span{char}, Casing, CultureInfo?)"/> from a window of a string.</summary>
    public static void Convert(string value, int start, int length, Span<char> destination, Casing casing, CultureInfo? culture)
    {
        if (casing == Casing.Unchanged || culture is not null)
        {
            // Culture conversion costs a TextInfo call per char, which the read does not change.
            Convert(value.AsSpan(start, length), destination, casing, culture);
            return;
        }
        char lo = IsUpper(casing) ? 'a' : 'A';
        for (int i = 0; i < length; i++)
        {
            char c = value[start + i];
            destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
        }
    }
#endif

    private static void ConvertAscii(ReadOnlySpan<char> source, Span<char> destination, bool upper)
    {
#if NET8_0_OR_GREATER
        // The vectorized Ascii helpers stop at the first non-ASCII character; copy it as is and carry on.
        while (true)
        {
            OperationStatus status = upper
                ? Ascii.ToUpper(source, destination, out int written)
                : Ascii.ToLower(source, destination, out written);
            if (status == OperationStatus.Done) return;
            destination[written] = source[written];
            source = source.Slice(written + 1);
            destination = destination.Slice(written + 1);
        }
#else
        char lo = upper ? 'a' : 'A';
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
        }
#endif
    }

    private static int IndexOfInRange(ReadOnlySpan<char> span, char lo, char hi)
    {
#if NET8_0_OR_GREATER
        return span.IndexOfAnyInRange(lo, hi);
#else
        for (int i = 0; i < span.Length; i++)
        {
            if ((uint)(span[i] - lo) <= (uint)(hi - lo)) return i;
        }
        return -1;
#endif
    }
}
