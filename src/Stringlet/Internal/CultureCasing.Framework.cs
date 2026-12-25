#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Globalization;
using System.Threading;

namespace Stringlets;

/// <summary>
/// Upper and lower case by one culture on .NET Framework, for text inside a longer string. A culture there cases each
/// character, and each surrogate pair, whatever stands around it, so the characters' cases are read from its
/// <see cref="TextInfo"/> once, in pages of 256, and kept.
/// </summary>
internal sealed class CultureCasing
{
    /// <summary>How many cultures are kept. A program that uses more converts copies in the others.</summary>
    private const int MaxCultures = 8;

    private static readonly CultureCasing?[] s_known = new CultureCasing?[MaxCultures];
    private static CultureCasing? s_last;

    private readonly string _name;
    private readonly TextInfo _textInfo;
    private readonly bool _plainAscii;
    private readonly char[]?[] _upper = new char[]?[256], _lower = new char[]?[256];

    // Pages known to hold no character that changes, as most past the alphabets do.
    private readonly bool[] _upperCaseless = new bool[256], _lowerCaseless = new bool[256];

    // For each high surrogate, which never changes by itself: 0 not known yet, 1 none of its pairs has another case, 2 some do.
    private readonly byte[] _pairCase = new byte[0x400];

    internal CultureCasing(TextInfo textInfo)
    {
        _name = textInfo.CultureName;
        _textInfo = textInfo;
        // Only the Turkish and Azeri cultures case an ASCII letter in another way, and only these two.
        _plainAscii = textInfo.ToUpper('i') == 'I' && textInfo.ToLower('I') == 'i';
    }

    /// <summary>The casing of a culture, or null when <see cref="MaxCultures"/> others are kept already.</summary>
    internal static CultureCasing? For(TextInfo textInfo)
    {
        // Cultures of one name case alike, and share the name's string.
        CultureCasing? last = s_last;
        return last is not null && ReferenceEquals(last._name, textInfo.CultureName) ? last : Find(textInfo);
    }

    private static CultureCasing? Find(TextInfo textInfo)
    {
        string name = textInfo.CultureName;
        for (int i = 0; i < s_known.Length; i++)
        {
            CultureCasing? known = Volatile.Read(ref s_known[i]);
            if (known is null)
            {
                var added = new CultureCasing(textInfo);
                known = Interlocked.CompareExchange(ref s_known[i], added, null) ?? added;
            }
            if (known._name == name)
            {
                Volatile.Write(ref s_last, known);
                return known;
            }
        }
        return null;
    }

    /// <summary>
    /// Converts a range of a string; <paramref name="result"/> is null when nothing changes. False when it meets a high
    /// surrogate with pairs that change, for the caller to convert a copy. The range is checked against the string first.
    /// </summary>
    internal unsafe bool TryChange(string text, int start, int length, bool upper, out string? result)
    {
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        result = null;
        fixed (char* p = text)
        {
            char* source = p + start;
            int first = FirstChange(source, length, upper);
            if (first < 0) return first == Unchanged;
            string changed = new('\0', length);
            fixed (char* destination = changed)
            {
                if (first > 0) PinnedCopy.Copy(source, destination, first);
                if (!Change(source, destination, first, length, upper)) return false;
            }
            result = changed;
            return true;
        }
    }

    /// <summary>
    /// Converts a span into the start of another. False when it meets a high surrogate with pairs that change; the
    /// destination may then hold part of the result.
    /// </summary>
    internal unsafe bool TryConvert(ReadOnlySpan<char> source, Span<char> destination, bool upper)
    {
        if (source.Length > destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        fixed (char* s = source)
        fixed (char* d = destination)
        {
            return Change(s, d, 0, source.Length, upper);
        }
    }

    /// <summary>Converts the ASCII letters of a span into the start of another, and copies the rest.</summary>
    internal static unsafe void ConvertAscii(ReadOnlySpan<char> source, Span<char> destination, bool upper)
    {
        int length = source.Length;
        if (length > destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        fixed (char* s = source)
        fixed (char* d = destination)
        {
            const ulong Each = 0x0001_0001_0001_0001UL, Bit7 = 0x80 * Each, AboveAscii = 0xFF80 * Each;
            char lo = upper ? 'a' : 'A';
            ulong firstLanes = Bit7 - lo * Each, endLanes = Bit7 - (lo + 26u) * Each;
            int i = 0;
            for (; i <= length - 4; i += 4)
            {
                ulong x = *(ulong*)(s + i);
                if ((x & AboveAscii) == 0)
                {
                    *(ulong*)(d + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & Bit7) >> 2);
                    continue;
                }
                for (int j = i; j < i + 4; j++)
                {
                    char c = s[j];
                    d[j] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                }
            }
            for (; i < length; i++)
            {
                char c = s[i];
                d[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
            }
        }
    }

    private unsafe bool Change(char* source, char* destination, int i, int length, bool upper)
    {
        while (true)
        {
            if (_plainAscii) i = ChangeAscii(source, destination, i, length, upper);
            if (i == length) return true;
            i = ChangeAny(source, destination, i, length, upper);
            if (i < 0) return false;
            if (i == length) return true;
        }
    }

    private const int Unchanged = -1, HasPairCase = -2;

    private unsafe int FirstChange(char* s, int length, bool upper)
    {
        char[] latin = Page(0, upper);
        for (int i = 0; i < length; i++)
        {
            char c = s[i];
            if (c >= 0x100) return FirstChangePastLatin(s, i, length, upper);
            if (latin[c] != c) return i;
        }
        return Unchanged;
    }

    private unsafe int FirstChangePastLatin(char* s, int i, int length, bool upper)
    {
        char[] latin = Page(0, upper), other = latin;
        int otherIndex = 0;
        for (; i < length; i++)
        {
            char c = s[i];
            if (c < 0x100)
            {
                if (latin[c] != c) return i;
                continue;
            }
            if (c >> 8 != otherIndex)
            {
                if (IsCaseless(c >> 8, upper)) continue;
                if (char.IsHighSurrogate(c))
                {
                    if (PairsHaveCase(c)) return HasPairCase;
                    continue;
                }
                otherIndex = c >> 8;
                other = Page(otherIndex, upper);
            }
            if (other[c & 0xFF] != c) return i;
        }
        return Unchanged;
    }

    private bool IsCaseless(int index, bool upper) => (upper ? _upperCaseless : _lowerCaseless)[index];

    /// <summary>Converts groups of four ASCII characters, and a last shorter one. Returns where it stopped.</summary>
    private static unsafe int ChangeAscii(char* s, char* d, int i, int length, bool upper)
    {
        const ulong Each = 0x0001_0001_0001_0001UL, Bit7 = 0x80 * Each, AboveAscii = 0xFF80 * Each;
        char lo = upper ? 'a' : 'A';
        ulong firstLanes = Bit7 - lo * Each, endLanes = Bit7 - (lo + 26u) * Each;
        for (; i <= length - 4; i += 4)
        {
            // Bit 7 of a lane is set by the first sum from lo on, and by the second from past the last letter on.
            ulong x = *(ulong*)(s + i);
            if ((x & AboveAscii) != 0) return i;
            *(ulong*)(d + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & Bit7) >> 2);
        }
        for (; i < length; i++)
        {
            char c = s[i];
            if (c > 0x7F) return i;
            d[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
        }
        return i;
    }

    /// <summary>
    /// Converts any characters, eight at a time, until the next eight are ASCII (where those are plain). Returns where it
    /// stopped, or <see cref="HasPairCase"/>.
    /// </summary>
    private unsafe int ChangeAny(char* s, char* d, int i, int length, bool upper)
    {
        const ulong AboveAscii = 0xFF80_FF80_FF80_FF80UL;
        char[] latin = Page(0, upper), other = latin;
        int otherStart = 0;
        char* from = s + i, stop = s + length;
        long toDestination = (byte*)d - (byte*)s;
        while (from < stop)
        {
            char* end = stop;
            if (stop - from >= 8)
            {
                if (_plainAscii && ((*(ulong*)from | *(ulong*)(from + 4)) & AboveAscii) == 0) return (int)(from - s);
                end = from + 8;
            }
            for (; from < end; from++)
            {
                char c = *from;
                // Compared with the arrays' lengths, so the JIT leaves out its own checks.
                if (c < (uint)latin.Length)
                {
                    c = latin[c];
                }
                else if ((uint)(c - otherStart) < (uint)other.Length)
                {
                    c = other[c - otherStart];
                }
                else if (!IsCaseless(c >> 8, upper))
                {
                    if (char.IsHighSurrogate(c))
                    {
                        if (PairsHaveCase(c)) return HasPairCase;
                    }
                    else
                    {
                        otherStart = c & 0xFF00;
                        other = Page(c >> 8, upper);
                        c = other[c & 0xFF];
                    }
                }
                *(char*)((byte*)from + toDestination) = c;
            }
        }
        return length;
    }

    private char[] Page(int index, bool upper) => (upper ? _upper : _lower)[index] ?? FillPage(index, upper);

    private char[] FillPage(int index, bool upper)
    {
        char[] page = new char[256];
        bool caseless = true;
        for (int i = 0; i < page.Length; i++)
        {
            char c = (char)((index << 8) | i);
            page[i] = upper ? _textInfo.ToUpper(c) : _textInfo.ToLower(c);
            caseless &= page[i] == c;
        }
        if (caseless) (upper ? _upperCaseless : _lowerCaseless)[index] = true;
        Volatile.Write(ref (upper ? _upper : _lower)[index], page);
        return page;
    }

    private bool PairsHaveCase(char high)
    {
        byte known = _pairCase[high & 0x3FF];
        return known == 0 ? FindPairCase(high) : known == 2;
    }

    /// <summary>Asks the culture about all 1024 pairs at once, the first time a high surrogate occurs.</summary>
    private bool FindPairCase(char high)
    {
        char[] pairs = new char[0x800];
        for (int i = 0; i < 0x400; i++)
        {
            pairs[2 * i] = high;
            pairs[2 * i + 1] = (char)(0xDC00 + i);
        }
        string all = new(pairs);
        bool found = !string.Equals(_textInfo.ToUpper(all), all, StringComparison.Ordinal) || !string.Equals(_textInfo.ToLower(all), all, StringComparison.Ordinal);
        _pairCase[high & 0x3FF] = found ? (byte)2 : (byte)1;
        return found;
    }
}
#endif
