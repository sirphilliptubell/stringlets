using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Stringlets;

internal enum ParseStatus : byte
{
    Ok,
    Format,
    Overflow,
}

/// <summary>
/// Invariant-culture integer and GUID parsing over a span, for targets without the BCL span overloads
/// (netstandard2.0). Gives the same results as modern .NET's <c>int.Parse(ReadOnlySpan&lt;char&gt;, NumberStyles,
/// IFormatProvider)</c> and <c>Guid.Parse(ReadOnlySpan&lt;char&gt;)</c>; the differential tests compare them.
/// Compiled on every target so tests and benchmarks can call it next to the BCL.
/// </summary>
internal static class InvariantParser
{
    /// <summary>
    /// Parses <paramref name="text"/> as an integer of <paramref name="bits"/> bits (8, 16, 32 or 64), in
    /// <c>NumberStyles.Integer</c> or, when <paramref name="hex"/>, <c>NumberStyles.HexNumber</c>.
    /// </summary>
    /// <remarks><paramref name="result"/> holds the value's two's-complement bits, for the caller to narrow with an unchecked cast.</remarks>
    public static ParseStatus TryParseInteger(ReadOnlySpan<char> text, bool hex, int bits, bool signed, out ulong result) =>
        hex ? TryParseHex(text, bits, out result) : TryParseDecimal(text, bits, signed, out result);

    /// <summary>Like <see cref="TryParseInteger"/>, but throws <see cref="FormatException"/> or <see cref="OverflowException"/>.</summary>
    public static ulong ParseInteger(ReadOnlySpan<char> text, bool hex, int bits, bool signed, string typeName)
    {
        ParseStatus status = TryParseInteger(text, hex, bits, signed, out ulong result);
        if (status != ParseStatus.Ok) ThrowParseFailure(status, typeName);
        return result;
    }

    [DoesNotReturn]
    internal static void ThrowParseFailure(ParseStatus status, string typeName)
    {
        if (status == ParseStatus.Overflow) throw new OverflowException($"Value was either too large or too small for {(typeName[0] is 'I' or 'U' ? "an" : "a")} {typeName}.");
        throw new FormatException("The input string was not in a correct format.");
    }

    // White space as NumberStyles.AllowLeadingWhite/AllowTrailingWhite define it: U+0009–U+000D and U+0020.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsWhite(char c) => c == ' ' || (uint)(c - '\t') <= '\r' - '\t';

    private static ParseStatus TryParseDecimal(ReadOnlySpan<char> text, int bits, bool signed, out ulong result)
    {
        result = 0;
        int i = 0;
        while (i < text.Length && IsWhite(text[i])) i++;

        bool negative = false;
        if (i < text.Length)
        {
            if (text[i] == '-')
            {
                negative = true;
                i++;
            }
            else if (text[i] == '+')
            {
                i++;
            }
        }
        if (i == text.Length || (uint)(text[i] - '0') > 9) return ParseStatus.Format;

        // The largest magnitude allowed: 2^(bits-1) for a negative signed value, 0 for a negative unsigned one
        // ("-0" is fine), otherwise the type's maximum.
        ulong max = bits == 64 ? ulong.MaxValue : (1UL << bits) - 1;
        if (signed) max >>= 1;
        ulong limit = !negative ? max : signed ? max + 1 : 0;

        ulong value = 0;
        bool overflow = false;
        do
        {
            uint digit = (uint)(text[i] - '0');
            // Keep consuming digits after an overflow: a later bad character is still a format error.
            if (!overflow)
            {
                if (limit < digit || value > (limit - digit) / 10) overflow = true;
                else value = value * 10 + digit;
            }
            i++;
        }
        while (i < text.Length && (uint)(text[i] - '0') <= 9);

        if (!TrailingIsValid(text, i)) return ParseStatus.Format;
        if (overflow) return ParseStatus.Overflow;
        result = negative ? unchecked(0UL - value) : value;
        return ParseStatus.Ok;
    }

    private static ParseStatus TryParseHex(ReadOnlySpan<char> text, int bits, out ulong result)
    {
        result = 0;
        int i = 0;
        while (i < text.Length && IsWhite(text[i])) i++;
        int maxDigits = bits / 4;
        int significant = 0;
        ulong value = 0;
        int start = i;
        int digit;
        while (i < text.Length && (digit = HexValue(text[i])) >= 0)
        {
            if (significant != 0 || digit != 0)
            {
                // Past the type's width: keep consuming so a later bad character is still a format error.
                if (++significant <= maxDigits) value = (value << 4) | (uint)digit;
            }
            i++;
        }
        if (i == start) return ParseStatus.Format;

        if (!TrailingIsValid(text, i)) return ParseStatus.Format;
        if (significant > maxDigits) return ParseStatus.Overflow;
        result = value;
        return ParseStatus.Ok;
    }

    /// <summary>After the digits: white space, then only <c>\0</c> characters (which the BCL ignores).</summary>
    private static bool TrailingIsValid(ReadOnlySpan<char> text, int i)
    {
        while (i < text.Length && IsWhite(text[i])) i++;
        for (; i < text.Length; i++)
        {
            if (text[i] != '\0') return false;
        }
        return true;
    }

    // ---- Guid ----
    // A port of the parsing in dotnet/runtime's Guid.cs (MIT license, Copyright (c) .NET Foundation and Contributors),
    // reduced to Guid.TryParse(ReadOnlySpan<char>) and checked against .NET 10 by the differential tests. Kept from the
    // original: the dispatch on the first character, the D format's lenient groups ('+' and "0x" prefixes) next to its
    // strict last 8 digits, and the X format's white space anywhere, any number of leading zeros, and 16-bit truncation.

    /// <summary>Parses <paramref name="text"/> as <c>Guid.TryParse(ReadOnlySpan&lt;char&gt;)</c> does on modern .NET.</summary>
    public static bool TryParseGuid(ReadOnlySpan<char> text, out Guid result)
    {
        result = default;
        text = text.Trim();
        if (text.Length == 0) return false;
        return text[0] switch
        {
            '(' => TryParseGuidEnclosed(text, ')', out result),
            '{' => text.IndexOf('-') >= 0 ? TryParseGuidEnclosed(text, '}', out result) : TryParseGuidX(text, out result),
            _ => text.IndexOf('-') >= 0 ? TryParseGuidD(text, out result) : TryParseGuidN(text, out result),
        };
    }

    // B and P: the D format between braces or parentheses.
    private static bool TryParseGuidEnclosed(ReadOnlySpan<char> text, char close, out Guid result)
    {
        result = default;
        return text.Length == 38 && text[37] == close && TryParseGuidD(text.Slice(1, 36), out result);
    }

    // e.g. "d85b1407-351d-4694-9392-03acc5870eb1"
    private static bool TryParseGuidD(ReadOnlySpan<char> text, out Guid result)
    {
        result = default;
        if (text.Length != 36 || text[8] != '-' || text[13] != '-' || text[18] != '-' || text[23] != '-') return false;

        // Fast path, as in the runtime: every group plain hex digits. The lenient readers below give the same values then.
        if (TryParseStrictHex(text.Slice(0, 8), out uint a)
            && TryParseStrictHex(text.Slice(9, 4), out uint b)
            && TryParseStrictHex(text.Slice(14, 4), out uint c)
            && TryParseStrictHex(text.Slice(19, 4), out uint de)
            && TryParseStrictHex(text.Slice(24, 4), out uint fg)
            && TryParseStrictHex(text.Slice(28, 8), out uint hk))
        {
            result = new Guid(a, (ushort)b, (ushort)c, (byte)(de >> 8), (byte)de, (byte)(fg >> 8), (byte)fg,
                (byte)(hk >> 24), (byte)(hk >> 16), (byte)(hk >> 8), (byte)hk);
            return true;
        }

        bool overflow = false;
        if (!TryParseGuidHex(text.Slice(0, 8), out a, ref overflow)
            || !TryParseGuidHex(text.Slice(9, 4), out b, ref overflow)
            || !TryParseGuidHex(text.Slice(14, 4), out c, ref overflow)
            || !TryParseGuidHex(text.Slice(19, 4), out de, ref overflow)
            || !TryParseGuidHex(text.Slice(24, 4), out fg, ref overflow)
            || !TryParseStrictHex(TrimGuidNuls(text), out hk))
        {
            return false;
        }
        result = new Guid(a, (ushort)b, (ushort)c, (byte)(de >> 8), (byte)de, (byte)(fg >> 8), (byte)fg,
            (byte)(hk >> 24), (byte)(hk >> 16), (byte)(hk >> 8), (byte)hk);
        return true;
    }

    /// <summary>
    /// The last eight characters of a D-format GUID, without the NULs at their end when the runtime ignores those: modern
    /// .NET reads them with its number parser, but only in a GUID with a '+' or "0x" somewhere. At least one is kept.
    /// </summary>
    private static ReadOnlySpan<char> TrimGuidNuls(ReadOnlySpan<char> text)
    {
        ReadOnlySpan<char> last = text.Slice(28, 8);
        if (last[7] != '\0' || text.IndexOfAny('+', 'x', 'X') < 0) return last;
#if !NET6_0_OR_GREATER
        if (!RuntimeQuirks.GuidIgnoresNulsAtEnd) return last;
#endif
        int length = 7;
        while (length > 1 && last[length - 1] == '\0') length--;
        return last.Slice(0, length);
    }

    // e.g. "d85b1407351d4694939203acc5870eb1": exactly 32 hex digits.
    private static bool TryParseGuidN(ReadOnlySpan<char> text, out Guid result)
    {
        result = default;
        if (text.Length != 32
            || !TryParseStrictHex(text.Slice(0, 8), out uint a)
            || !TryParseStrictHex(text.Slice(8, 8), out uint bc)
            || !TryParseStrictHex(text.Slice(16, 8), out uint dg)
            || !TryParseStrictHex(text.Slice(24, 8), out uint hk))
        {
            return false;
        }
        result = new Guid(a, (ushort)(bc >> 16), (ushort)bc, (byte)(dg >> 24), (byte)(dg >> 16), (byte)(dg >> 8), (byte)dg,
            (byte)(hk >> 24), (byte)(hk >> 16), (byte)(hk >> 8), (byte)hk);
        return true;
    }

    private const int StackWhiteSpaceLimit = 256;

    // e.g. "{0xd85b1407,0x351d,0x4694,{0x93,0x92,0x03,0xac,0xc5,0x87,0x0e,0xb1}}", with white space allowed anywhere.
    private static bool TryParseGuidX(ReadOnlySpan<char> text, out Guid result)
    {
        int white = 0;
        foreach (char ch in text)
        {
            if (char.IsWhiteSpace(ch)) white++;
        }
        if (white == 0) return TryParseGuidXCompact(text, out result);

        // The runtime copies the text without its white space into a new array; this copies into a stack or pooled buffer.
        int length = text.Length - white;
        char[]? rented = null;
        Span<char> buffer = length <= StackWhiteSpaceLimit ? stackalloc char[StackWhiteSpaceLimit] : (rented = System.Buffers.ArrayPool<char>.Shared.Rent(length));
        try
        {
            int n = 0;
            foreach (char ch in text)
            {
                if (!char.IsWhiteSpace(ch)) buffer[n++] = ch;
            }
            return TryParseGuidXCompact(buffer.Slice(0, n), out result);
        }
        finally
        {
            if (rented is not null) System.Buffers.ArrayPool<char>.Shared.Return(rented);
        }
    }

    private static bool TryParseGuidXCompact(ReadOnlySpan<char> text, out Guid result)
    {
        result = default;
        if (text.Length == 0 || text[0] != '{' || !IsHexPrefix(text, 1)) return false;

        bool overflow = false;
        int start = 3;
        int length = text.Slice(start).IndexOf(',');
        if (length <= 0 || !TryParseGuidHex(text.Slice(start, length), out uint a, ref overflow) || overflow) return false;

        if (!IsHexPrefix(text, start + length + 1)) return false;
        start += length + 3;
        length = text.Slice(start).IndexOf(',');
        if (length <= 0 || !TryParseGuidHex(text.Slice(start, length), out uint b, ref overflow) || overflow) return false;

        if (!IsHexPrefix(text, start + length + 1)) return false;
        start += length + 3;
        length = text.Slice(start).IndexOf(',');
        if (length <= 0 || !TryParseGuidHex(text.Slice(start, length), out uint c, ref overflow) || overflow) return false;

        if ((uint)text.Length <= (uint)(start + length + 1) || text[start + length + 1] != '{') return false;

        Span<byte> bytes = stackalloc byte[8];
        length++;
        for (int i = 0; i < 8; i++)
        {
            if (!IsHexPrefix(text, start + length + 1)) return false;
            start += length + 3;
            length = text.Slice(start).IndexOf(i < 7 ? ',' : '}');
            if (length <= 0) return false;
            if (!TryParseGuidHex(text.Slice(start, length), out uint value, ref overflow) || overflow || value > byte.MaxValue) return false;
            bytes[i] = (byte)value;
        }

        if (start + length + 1 >= text.Length || text[start + length + 1] != '}') return false;
        if (start + length + 1 != text.Length - 1) return false;

        // The runtime truncates the second and third parts to 16 bits.
        result = new Guid(a, (ushort)b, (ushort)c, bytes[0], bytes[1], bytes[2], bytes[3], bytes[4], bytes[5], bytes[6], bytes[7]);
        return true;
    }

    private static bool IsHexPrefix(ReadOnlySpan<char> text, int i) =>
        i + 1 < text.Length && text[i] == '0' && (text[i + 1] | 0x20) == 'x';

    /// <summary>
    /// The runtime's lenient group reader: one optional '+', then an optional "0x", then hex digits (none is fine);
    /// more than 8 significant digits sets <paramref name="overflow"/>.
    /// </summary>
    private static bool TryParseGuidHex(ReadOnlySpan<char> text, out uint result, ref bool overflow)
    {
        if (text.Length > 0)
        {
            if (text[0] == '+') text = text.Slice(1);
            if (text.Length > 1 && text[0] == '0' && (text[1] | 0x20) == 'x') text = text.Slice(2);
        }

        int i = 0;
        while (i < text.Length && text[i] == '0') i++;

        int digits = 0;
        uint value = 0;
        for (; i < text.Length; i++)
        {
            int digit = HexValue(text[i]);
            if (digit < 0)
            {
                if (digits > 8) overflow = true;
                result = 0;
                return false;
            }
            value = unchecked(value * 16 + (uint)digit);
            digits++;
        }
        if (digits > 8) overflow = true;
        result = value;
        return true;
    }

    /// <summary>Exactly <paramref name="text"/>.Length hex digits (at most 8), nothing else.</summary>
    private static bool TryParseStrictHex(ReadOnlySpan<char> text, out uint result)
    {
        uint value = 0;
        foreach (char ch in text)
        {
            int digit = HexValue(ch);
            if (digit < 0)
            {
                result = 0;
                return false;
            }
            value = (value << 4) | (uint)digit;
        }
        result = value;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int HexValue(char c)
    {
        if ((uint)(c - '0') <= 9) return c - '0';
        uint lower = (uint)(c | 0x20) - 'a';
        return lower <= 'f' - 'a' ? (int)lower + 10 : -1;
    }
}
