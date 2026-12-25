#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// <see cref="ToString(Casing)"/> on .NET Framework for ASCII casing, and for invariant casing when the text from
    /// <paramref name="first"/> on is ASCII (<paramref name="requireAscii"/>; returns null otherwise). Letters are
    /// flipped four at a time where four characters are ASCII. The fields are copied to locals and checked against
    /// their own string first, so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe string? CaseAsciiFramework(int first, bool upper, bool requireAscii)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)first > (uint)length) ThrowHelper.ThrowArgumentOutOfRange("this");
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL;
        fixed (char* chars = text)
        {
            char* source = chars + start;
            if (requireAscii)
            {
                int k = first;
                for (; k <= length - 8; k += 8)
                {
                    if (((*(ulong*)(source + k) | *(ulong*)(source + k + 4)) & HighBits) != 0) return null;
                }
                for (; k < length; k++)
                {
                    if (source[k] > 0x7F) return null;
                }
            }
            char lo = upper ? 'a' : 'A';
            ulong firstLanes = 0x0080_0080_0080_0080UL - lo * 0x0001_0001_0001_0001UL;
            ulong endLanes = 0x0080_0080_0080_0080UL - (lo + 26u) * 0x0001_0001_0001_0001UL;
            string result = new('\0', length);
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)first * sizeof(char));
                int i = first;
                for (; i <= length - 4; i += 4)
                {
                    ulong x = *(ulong*)(source + i);
                    if ((x & HighBits) == 0)
                    {
                        *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & 0x0080_0080_0080_0080UL) >> 2);
                    }
                    else
                    {
                        for (int j = i; j < i + 4; j++)
                        {
                            char c = source[j];
                            destination[j] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                        }
                    }
                }
                for (; i < length; i++)
                {
                    char c = source[i];
                    destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                }
            }
            return result;
        }
    }

    /// <summary>
    /// <see cref="ToString(Casing)"/> on .NET Framework, of a view that isn't empty. ASCII casing, and invariant casing of
    /// ASCII text, flip bits (ADR 0004); the rest reads the culture's tables.
    /// </summary>
    private string ToStringCasedFramework(Casing casing)
    {
        bool upper = casing is Casing.Upper or Casing.UpperInvariant or Casing.UpperAscii;
        if (casing is Casing.Upper or Casing.Lower) return ToStringByCulture(CultureInfo.CurrentCulture, upper);
        bool invariant = casing is Casing.UpperInvariant or Casing.LowerInvariant;
        string text = _value!;
        int start = _start, length = _length;
        char lo = upper ? 'a' : 'A';
        for (int i = 0; i < length; i++)
        {
            char c = text[start + i];
            if ((uint)(c - lo) <= 'z' - 'a') return CaseAsciiFramework(i, upper, requireAscii: invariant) ?? ToStringByCulture(CultureInfo.InvariantCulture, upper);
            if (c > 0x7F && invariant) return ToStringByCulture(CultureInfo.InvariantCulture, upper);
        }
        return ToString();
    }

    /// <summary><see cref="ToString(Casing)"/> by a culture. Not inlined: its locals cost the ASCII path about 15 ns.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private string ToStringByCulture(CultureInfo culture, bool toUpper)
    {
        if (TryChangeCase(culture, toUpper, out string? changed)) return changed ?? ToString();
        return toUpper ? culture.TextInfo.ToUpper(ToString()) : culture.TextInfo.ToLower(ToString());
    }

    /// <summary>
    /// Converts by a culture's tables. <paramref name="result"/> is null when nothing changes. False when the caller has to
    /// convert a copy (see <see cref="CultureCasing"/>).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryChangeCase(CultureInfo culture, bool toUpper, out string? result)
    {
        result = null;
        CultureCasing? tables = CultureCasing.For(culture.TextInfo);
        return tables is not null && tables.TryChange(_value!, _start, _length, toUpper, out result);
    }
}
#endif
