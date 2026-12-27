#if NET8_0_OR_GREATER
using System;
using System.Globalization;
using System.Threading;

namespace Stringlets;

/// <summary>
/// Upper and lower case by one culture that cases ASCII letters as usual. A culture cases each character, and each surrogate
/// pair, whatever stands around it, so the characters' cases are taken from its <see cref="TextInfo"/> once, in pages of 256,
/// and kept: they follow the runtime's globalization mode (ICU, NLS or invariant).
/// </summary>
internal sealed class CultureCasing
{
    /// <summary>How many cultures are kept. Text in any other is converted by the culture itself.</summary>
    private const int MaxCultures = 8;

    /// <summary><see cref="IndexOfChange"/>: nothing changes.</summary>
    internal const int NoChange = -1;

    /// <summary><see cref="IndexOfChange"/>: a surrogate comes before any character that changes.</summary>
    internal const int Unknown = -2;

    // Stands for every page that holds no character that changes, as most past the alphabets do. Before Invariant, whose initializer uses it.
    private static readonly char[] s_caseless = [];

    internal static readonly CultureCasing Invariant = new(CultureInfo.InvariantCulture);

    private static readonly CultureCasing?[] s_known = new CultureCasing?[MaxCultures];
    private static CultureCasing? s_last;

    private readonly bool _plainAscii;
    private readonly CultureInfo _culture;

    // The instance of the culture that a caller last passed, which For recognizes without comparing names.
    private CultureInfo _seen;

    private readonly TextInfo _textInfo;
    private readonly char[] _upperLatin, _lowerLatin;
    private readonly char[]?[] _upper = new char[]?[0x100], _lower = new char[]?[0x100];

    private CultureCasing(CultureInfo culture)
    {
        _culture = _seen = culture;
        _textInfo = culture.TextInfo;
        _upperLatin = Page(0, toUpper: true);
        _lowerLatin = Page(0, toUpper: false);
        // The Turkish and Azeri cultures case i and I in another way.
        _plainAscii = _upperLatin['i'] == 'I' && _lowerLatin['I'] == 'i';
    }

    /// <summary>The casing of a culture, or null when it cases ASCII letters in its own way or too many others are kept already.</summary>
    internal static CultureCasing? For(CultureInfo culture)
    {
        CultureCasing? last = s_last;
        if (last is not null && ReferenceEquals(last._seen, culture)) return last;
        return ReferenceEquals(culture, CultureInfo.InvariantCulture) ? Invariant : Find(culture);
    }

    private static CultureCasing? Find(CultureInfo culture)
    {
        // A derived culture may change its TextInfo.
        if (culture.GetType() != typeof(CultureInfo)) return null;
        for (int i = 0; i < s_known.Length; i++)
        {
            CultureCasing? known = Volatile.Read(ref s_known[i]);
            if (known is null)
            {
                // The runtime's own instance of the culture, which outlives a caller's.
                var added = new CultureCasing(CultureInfo.GetCultureInfo(culture.Name));
                known = Interlocked.CompareExchange(ref s_known[i], added, null) ?? added;
            }
            // Cultures of one name case alike.
            if (known._textInfo.CultureName != culture.TextInfo.CultureName) continue;
            if (!known._plainAscii) return null;
            Volatile.Write(ref known._seen, culture);
            Volatile.Write(ref s_last, known);
            return known;
        }
        return null;
    }

    /// <summary>The culture these cases are from, as the instance a caller last passed: <see cref="For"/> then finds it without comparing names.</summary>
    internal CultureInfo Culture => Volatile.Read(ref _seen);

    /// <summary>The upper or lower case of U+0000 to U+00FF.</summary>
    internal char[] Latin(bool toUpper) => toUpper ? _upperLatin : _lowerLatin;

    private char[] Page(int index, bool toUpper) => (toUpper ? _upper : _lower)[index] ?? FillPage(index, toUpper);

    private char[] FillPage(int index, bool toUpper)
    {
        var page = new char[0x100];
        bool caseless = true;
        for (int i = 0; i < page.Length; i++)
        {
            char c = (char)((index << 8) | i);
            page[i] = toUpper ? _textInfo.ToUpper(c) : _textInfo.ToLower(c);
            caseless &= page[i] == c;
        }
        if (caseless) page = s_caseless;
        Volatile.Write(ref (toUpper ? _upper : _lower)[index], page);
        return page;
    }

    /// <summary>The first character that changes, <see cref="NoChange"/> or <see cref="Unknown"/>.</summary>
    internal int IndexOfChange(ReadOnlySpan<char> source, bool toUpper)
    {
        char[] latin = toUpper ? _upperLatin : _lowerLatin, other = latin;
        int otherIndex = 0;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c < latin.Length)
            {
                if (latin[c] != c) return i;
                continue;
            }
            if (c >> 8 != otherIndex)
            {
                if (char.IsSurrogate(c)) return Unknown;
                otherIndex = c >> 8;
                other = Page(otherIndex, toUpper);
            }
            int k = c & 0xFF;
            if (k < other.Length && other[k] != c) return i;
        }
        return NoChange;
    }

    /// <summary>Converts text into the start of a span that is at least as long; from the first surrogate on, by the culture.</summary>
    internal void Convert(ReadOnlySpan<char> source, Span<char> destination, bool toUpper)
    {
        char[] latin = toUpper ? _upperLatin : _lowerLatin, other = latin;
        int i = 0, otherIndex = 0;
        while (i < source.Length)
        {
            char c = source[i];
            if (c < 0x80)
            {
                i += OrdinalCasing.ChangeAsciiBlocks(source.Slice(i), destination.Slice(i), toUpper);
                for (; i < source.Length && (c = source[i]) < 0x80; i++) destination[i] = latin[c];
                continue;
            }
            if (c < latin.Length)
            {
                destination[i++] = latin[c];
                continue;
            }
            if (c >> 8 != otherIndex)
            {
                if (char.IsSurrogate(c))
                {
                    if (toUpper) source.Slice(i).ToUpper(destination.Slice(i), _culture);
                    else source.Slice(i).ToLower(destination.Slice(i), _culture);
                    return;
                }
                otherIndex = c >> 8;
                other = Page(otherIndex, toUpper);
            }
            int k = c & 0xFF;
            destination[i++] = k < other.Length ? other[k] : c;
        }
    }
}
#endif
