using System;
using System.Globalization;

namespace Stringlets;

// Parsing integers and GUIDs with invariant culture (spec: number-parsing). On net6.0+ each member delegates to the BCL's
// span overload; on netstandard2.0 to InvariantParser, which gives the same results as modern .NET.
public readonly partial struct Stringlet
{
    /// <summary>Returns whether <paramref name="style"/> is <see cref="NumberStyles.HexNumber"/>; throws unless it is that or <see cref="NumberStyles.Integer"/>.</summary>
    private static bool IsHexStyle(NumberStyles style)
    {
        if (style == NumberStyles.HexNumber) return true;
        if (style != NumberStyles.Integer) ThrowHelper.ThrowArgument("Only NumberStyles.Integer and NumberStyles.HexNumber are supported.", nameof(style));
        return false;
    }

    #region Byte

    /// <summary>
    /// Tries to parse this view as a <see cref="byte"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="byte"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out byte n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    /// <example>
    /// <code>
    /// Console.WriteLine("42".AsStringlet().TryParse(out int answer)); // True
    /// Console.WriteLine(answer); // 42
    /// Console.WriteLine("4x".AsStringlet().TryParse(out int _)); // False
    /// </code>
    /// </example>
    public bool TryParse(out byte result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as a <see cref="byte"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="byte"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out byte result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return byte.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 8, false, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((byte)bits) : (byte)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as a <see cref="byte"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>byte.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="byte"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("255".AsStringlet().ParseByte()); // 255
    /// </code>
    /// </example>
    public byte ParseByte() => ParseByte(NumberStyles.Integer);

    /// <summary>Parses this view as a <see cref="byte"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="byte"/>.</exception>
    public byte ParseByte(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return byte.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((byte)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 8, false, "Byte"));
#endif
    }

    #endregion

    #region SByte

    /// <summary>
    /// Tries to parse this view as a <see cref="sbyte"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="sbyte"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out sbyte n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out sbyte result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as a <see cref="sbyte"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="sbyte"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out sbyte result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return sbyte.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 8, true, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((sbyte)bits) : (sbyte)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as a <see cref="sbyte"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>sbyte.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="sbyte"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("-8".AsStringlet().ParseSByte()); // -8
    /// </code>
    /// </example>
    public sbyte ParseSByte() => ParseSByte(NumberStyles.Integer);

    /// <summary>Parses this view as a <see cref="sbyte"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="sbyte"/>.</exception>
    public sbyte ParseSByte(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return sbyte.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((sbyte)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 8, true, "SByte"));
#endif
    }

    #endregion

    #region Int16

    /// <summary>
    /// Tries to parse this view as an <see cref="short"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="short"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out short n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out short result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as an <see cref="short"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="short"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out short result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return short.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 16, true, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((short)bits) : (short)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as an <see cref="short"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>short.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="short"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("-1234".AsStringlet().ParseInt16()); // -1234
    /// </code>
    /// </example>
    public short ParseInt16() => ParseInt16(NumberStyles.Integer);

    /// <summary>Parses this view as an <see cref="short"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="short"/>.</exception>
    public short ParseInt16(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return short.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((short)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 16, true, "Int16"));
#endif
    }

    #endregion

    #region UInt16

    /// <summary>
    /// Tries to parse this view as an <see cref="ushort"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="ushort"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out ushort n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out ushort result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as an <see cref="ushort"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="ushort"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out ushort result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return ushort.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 16, false, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((ushort)bits) : (ushort)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as an <see cref="ushort"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>ushort.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="ushort"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("65535".AsStringlet().ParseUInt16()); // 65535
    /// </code>
    /// </example>
    public ushort ParseUInt16() => ParseUInt16(NumberStyles.Integer);

    /// <summary>Parses this view as an <see cref="ushort"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="ushort"/>.</exception>
    public ushort ParseUInt16(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return ushort.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((ushort)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 16, false, "UInt16"));
#endif
    }

    #endregion

    #region Int32

    /// <summary>
    /// Tries to parse this view as an <see cref="int"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="int"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out int n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out int result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as an <see cref="int"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="int"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out int result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return int.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 32, true, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((int)bits) : (int)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as an <see cref="int"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>int.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="int"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("id=42".AsStringlet().After('=').ParseInt32()); // 42
    /// </code>
    /// </example>
    public int ParseInt32() => ParseInt32(NumberStyles.Integer);

    /// <summary>Parses this view as an <see cref="int"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="int"/>.</exception>
    public int ParseInt32(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return int.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((int)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 32, true, "Int32"));
#endif
    }

    #endregion

    #region UInt32

    /// <summary>
    /// Tries to parse this view as an <see cref="uint"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="uint"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out uint n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out uint result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as an <see cref="uint"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="uint"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out uint result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return uint.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 32, false, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((uint)bits) : (uint)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as an <see cref="uint"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>uint.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="uint"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("4000000000".AsStringlet().ParseUInt32()); // 4000000000
    /// </code>
    /// </example>
    public uint ParseUInt32() => ParseUInt32(NumberStyles.Integer);

    /// <summary>Parses this view as an <see cref="uint"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="uint"/>.</exception>
    public uint ParseUInt32(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return uint.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((uint)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 32, false, "UInt32"));
#endif
    }

    #endregion

    #region Int64

    /// <summary>
    /// Tries to parse this view as an <see cref="long"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="long"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out long n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out long result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as an <see cref="long"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="long"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out long result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return long.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 64, true, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((long)bits) : (long)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as an <see cref="long"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>long.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="long"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("-9000000000".AsStringlet().ParseInt64()); // -9000000000
    /// </code>
    /// </example>
    public long ParseInt64() => ParseInt64(NumberStyles.Integer);

    /// <summary>Parses this view as an <see cref="long"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="long"/>.</exception>
    public long ParseInt64(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return long.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((long)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 64, true, "Int64"));
#endif
    }

    #endregion

    #region UInt64

    /// <summary>
    /// Tries to parse this view as an <see cref="ulong"/> with invariant culture and <see cref="NumberStyles.Integer"/>
    /// (optional surrounding white space and a leading <c>+</c> or <c>-</c>), without allocating.
    /// </summary>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="ulong"/> in range.</returns>
    /// <remarks>
    /// The <see cref="TryParse(out int)"/> overloads differ only by the result type, so declare it (<c>out ulong n</c>, not
    /// <c>out var n</c>). The null state parses like an empty view.
    /// </remarks>
    public bool TryParse(out ulong result) => TryParse(NumberStyles.Integer, out result);

    /// <summary>Tries to parse this view as an <see cref="ulong"/> with invariant culture, without allocating.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <param name="result">The value, or 0 when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid <see cref="ulong"/> in range.</returns>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    public bool TryParse(NumberStyles style, out ulong result)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return ulong.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result);
#else
        bool ok = InvariantParser.TryParseInteger(AsSpan(), IsHexStyle(style), 64, false, out ulong bits) == ParseStatus.Ok;
        result = ok ? unchecked((ulong)bits) : (ulong)0;
        return ok;
#endif
    }

    /// <summary>Parses this view as an <see cref="ulong"/> with invariant culture and <see cref="NumberStyles.Integer"/>, like <c>ulong.Parse(s, CultureInfo.InvariantCulture)</c>.</summary>
    /// <exception cref="FormatException">The view is not a valid integer.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="ulong"/>.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("18000000000000000000".AsStringlet().ParseUInt64()); // 18000000000000000000
    /// </code>
    /// </example>
    public ulong ParseUInt64() => ParseUInt64(NumberStyles.Integer);

    /// <summary>Parses this view as an <see cref="ulong"/> with invariant culture.</summary>
    /// <param name="style"><see cref="NumberStyles.Integer"/>, or <see cref="NumberStyles.HexNumber"/> for hex digits without sign or prefix (read as two's complement).</param>
    /// <exception cref="ArgumentException"><paramref name="style"/> is neither <see cref="NumberStyles.Integer"/> nor <see cref="NumberStyles.HexNumber"/>.</exception>
    /// <exception cref="FormatException">The view is not a valid integer in that style.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="ulong"/>.</exception>
    public ulong ParseUInt64(NumberStyles style)
    {
#if NET6_0_OR_GREATER
        IsHexStyle(style);
        return ulong.Parse(AsSpan(), style, NumberFormatInfo.InvariantInfo);
#else
        return unchecked((ulong)InvariantParser.ParseInteger(AsSpan(), IsHexStyle(style), 64, false, "UInt64"));
#endif
    }

    #endregion

    #region Guid

    /// <summary>
    /// Tries to parse this view as a <see cref="Guid"/>, accepting what <c>Guid.Parse</c> accepts (the D, N, B, P and X
    /// formats, with surrounding white space), without allocating.
    /// </summary>
    /// <param name="result">The GUID, or <see cref="Guid.Empty"/> when parsing fails.</param>
    /// <returns><see langword="true"/> when the whole view is a valid GUID.</returns>
    /// <remarks>Declare the result type (<c>out Guid g</c>, not <c>out var g</c>). The null state parses like an empty view.</remarks>
    public bool TryParse(out Guid result)
    {
#if NET6_0_OR_GREATER
        if (!IsGuidXFormat(AsSpan())) return Guid.TryParse(AsSpan(), out result);
#endif
        return InvariantParser.TryParseGuid(AsSpan(), out result);
    }

    /// <summary>Parses this view as a <see cref="Guid"/>, accepting what <c>Guid.Parse</c> accepts (the D, N, B, P and X formats).</summary>
    /// <exception cref="FormatException">The view is not a valid GUID.</exception>
    /// <example>
    /// <code>
    /// Stringlet id = "0f8fad5b-d9cb-469f-a165-70867728950e";
    /// Console.WriteLine(id.ParseGuid() == new Guid("0f8fad5b-d9cb-469f-a165-70867728950e")); // True
    /// </code>
    /// </example>
    public Guid ParseGuid()
    {
#if NET6_0_OR_GREATER
        if (!IsGuidXFormat(AsSpan())) return Guid.Parse(AsSpan());
#endif
        if (!InvariantParser.TryParseGuid(AsSpan(), out Guid result)) throw new FormatException("Unrecognized Guid format.");
        return result;
    }

#if NET6_0_OR_GREATER

    /// <summary>
    /// Whether the BCL would read <paramref name="span"/> in the X format (<c>{0x…,…}</c>). <c>Guid.TryParse</c> allocates a
    /// copy of X-format text that has white space inside; <see cref="InvariantParser"/> gives the same result without one.
    /// </summary>
    private static bool IsGuidXFormat(ReadOnlySpan<char> span)
    {
        if (span.Length == 0 || (span[0] != '{' && !char.IsWhiteSpace(span[0]))) return false;
        span = span.TrimStart();
        return span.Length != 0 && span[0] == '{' && span.IndexOf('-') < 0;
    }
#endif

    #endregion
}
