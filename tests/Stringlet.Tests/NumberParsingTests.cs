using System.Collections.Generic;
using System.Globalization;

namespace Stringlets.Tests;

/// <summary>Parsing integers and GUIDs with invariant culture (spec: number-parsing).</summary>
public class NumberParsingTests
{
    private static readonly NumberFormatInfo Inv = NumberFormatInfo.InvariantInfo;

    // ---- Examples: integers ----

    [Test]
    public async Task DecimalWithWhiteSpaceAndSign()
    {
        await Assert.That(((Stringlet)" -42 ").TryParse(out int n)).IsTrue();
        await Assert.That(n).IsEqualTo(-42);
    }

    [Test]
    public async Task ASlice()
    {
        var s = new Stringlet("id:1234;", 3, 4);
        await Assert.That(s.ParseInt32()).IsEqualTo(1234);
    }

    [Test]
    public async Task EachIntegerType()
    {
        Stringlet s = "200";
        await Assert.That(s.TryParse(out byte b) && b == 200).IsTrue();
        await Assert.That(s.TryParse(out short sh) && sh == 200).IsTrue();
        await Assert.That(s.TryParse(out ushort us) && us == 200).IsTrue();
        await Assert.That(s.TryParse(out int i) && i == 200).IsTrue();
        await Assert.That(s.TryParse(out uint ui) && ui == 200).IsTrue();
        await Assert.That(s.TryParse(out long l) && l == 200).IsTrue();
        await Assert.That(s.TryParse(out ulong ul) && ul == 200).IsTrue();
        await Assert.That(s.TryParse(out sbyte sb)).IsFalse();
        await Assert.That(sb).IsEqualTo((sbyte)0);
        await Assert.That(() => s.ParseSByte()).Throws<OverflowException>();
    }

    [Test]
    public async Task Overflow() => await Assert.That(() => ((Stringlet)"99999999999").ParseInt32()).Throws<OverflowException>();

    [Test]
    public async Task FormatErrorAfterTooManyDigits() => await Assert.That(() => ((Stringlet)"99999999999x").ParseInt32()).Throws<FormatException>();

    [Test]
    public async Task NegativeZeroAndNegativeUnsigned()
    {
        await Assert.That(((Stringlet)"-0").TryParse(out uint zero) && zero == 0).IsTrue();
        await Assert.That(((Stringlet)"-1").TryParse(out uint _)).IsFalse();
        await Assert.That(() => ((Stringlet)"-1").ParseUInt32()).Throws<OverflowException>();
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    [Arguments("-")]
    [Arguments("+-1")]
    [Arguments("1_000")]
    [Arguments("\u0663")]
    [Arguments("\u00A042")]
    public async Task RejectedCharacters(string text)
    {
        await Assert.That(((Stringlet)text).TryParse(out int n)).IsFalse();
        await Assert.That(n).IsEqualTo(0);
    }

    [Test]
    public async Task TrailingNullCharacters()
    {
        await Assert.That(((Stringlet)"42\0\0").TryParse(out int n) && n == 42).IsTrue();
        await Assert.That(((Stringlet)"42\0x").TryParse(out int _)).IsFalse();
    }

    [Test]
    public async Task TwosComplementHex()
    {
        await Assert.That(((Stringlet)"FFFFFFFF").TryParse(NumberStyles.HexNumber, out int n)).IsTrue();
        await Assert.That(n).IsEqualTo(-1);
    }

    [Test]
    public async Task HexLeadingZerosAndOverflow()
    {
        await Assert.That(((Stringlet)"0000000080000000").ParseInt32(NumberStyles.HexNumber)).IsEqualTo(int.MinValue);
        await Assert.That(() => ((Stringlet)"100000000").ParseInt32(NumberStyles.HexNumber)).Throws<OverflowException>();
    }

    [Test]
    public async Task HexPrefixAndSignRejected()
    {
        await Assert.That(((Stringlet)"0x1F").TryParse(NumberStyles.HexNumber, out int _)).IsFalse();
        await Assert.That(((Stringlet)"-1").TryParse(NumberStyles.HexNumber, out int _)).IsFalse();
    }

    [Test]
    public async Task UnsupportedStyle()
    {
        await Assert.That(Assert.Throws<ArgumentException>(() => ((Stringlet)"1").TryParse(NumberStyles.Number, out int _)).ParamName).IsEqualTo("style");
        await Assert.That(Assert.Throws<ArgumentException>(() => ((Stringlet)"1").ParseUInt64(NumberStyles.None)).ParamName).IsEqualTo("style");
    }

    [Test]
    public async Task NullStateIntegers()
    {
        await Assert.That(default(Stringlet).TryParse(out int n)).IsFalse();
        await Assert.That(n).IsEqualTo(0);
        await Assert.That(() => default(Stringlet).ParseInt64()).Throws<FormatException>();
    }

    // ---- Differential: integers ----

    /// <summary>One integer type: how the BCL, the public members and the portable parser each parse it, as 64-bit values.</summary>
    private sealed class IntegerType
    {
        public string Name = "";
        public int Bits;
        public bool Signed;
        public Func<string, NumberStyles, object> Bcl = null!;
        public Func<Stringlet, NumberStyles, (bool Ok, long Value)> Try = null!;
        public Func<Stringlet, NumberStyles, object> Parse = null!;

        public override string ToString() => Name;

        /// <summary>The portable parser's bits as the BCL's boxed value would read, for comparing.</summary>
        public object Narrow(ulong bits) => Name switch
        {
            "Byte" => (object)unchecked((byte)bits),
            "SByte" => unchecked((sbyte)bits),
            "Int16" => unchecked((short)bits),
            "UInt16" => unchecked((ushort)bits),
            "Int32" => unchecked((int)bits),
            "UInt32" => unchecked((uint)bits),
            "Int64" => unchecked((long)bits),
            _ => bits,
        };
    }

    private static readonly IntegerType[] Types =
    {
        new() { Name = "Byte", Bits = 8, Signed = false, Bcl = (s, st) => Bcl(s, st, (x, y) => byte.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out byte r), r), Parse = (v, st) => v.ParseByte(st) },
        new() { Name = "SByte", Bits = 8, Signed = true, Bcl = (s, st) => Bcl(s, st, (x, y) => sbyte.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out sbyte r), r), Parse = (v, st) => v.ParseSByte(st) },
        new() { Name = "Int16", Bits = 16, Signed = true, Bcl = (s, st) => Bcl(s, st, (x, y) => short.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out short r), r), Parse = (v, st) => v.ParseInt16(st) },
        new() { Name = "UInt16", Bits = 16, Signed = false, Bcl = (s, st) => Bcl(s, st, (x, y) => ushort.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out ushort r), r), Parse = (v, st) => v.ParseUInt16(st) },
        new() { Name = "Int32", Bits = 32, Signed = true, Bcl = (s, st) => Bcl(s, st, (x, y) => int.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out int r), r), Parse = (v, st) => v.ParseInt32(st) },
        new() { Name = "UInt32", Bits = 32, Signed = false, Bcl = (s, st) => Bcl(s, st, (x, y) => uint.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out uint r), r), Parse = (v, st) => v.ParseUInt32(st) },
        new() { Name = "Int64", Bits = 64, Signed = true, Bcl = (s, st) => Bcl(s, st, (x, y) => long.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out long r), r), Parse = (v, st) => v.ParseInt64(st) },
        new() { Name = "UInt64", Bits = 64, Signed = false, Bcl = (s, st) => Bcl(s, st, (x, y) => ulong.Parse(x, y, Inv)), Try = (v, st) => (v.TryParse(st, out ulong r), unchecked((long)r)), Parse = (v, st) => v.ParseUInt64(st) },
    };

#if NETFRAMEWORK
    // .NET Framework has no span overloads: the oracle is its string overload.
    private static object Bcl<T>(string s, NumberStyles style, Func<string, NumberStyles, T> parse) where T : notnull
#else
    private delegate T SpanParse<T>(ReadOnlySpan<char> s, NumberStyles style);

    private static object Bcl<T>(string s, NumberStyles style, SpanParse<T> parse) where T : notnull
#endif
    {
        try
        {
            return parse(s, style);
        }
        catch (FormatException)
        {
            return typeof(FormatException);
        }
        catch (OverflowException)
        {
            return typeof(OverflowException);
        }
    }

    private static object Outcome(Func<object> f)
    {
        try
        {
            return f();
        }
        catch (FormatException)
        {
            return typeof(FormatException);
        }
        catch (OverflowException)
        {
            return typeof(OverflowException);
        }
    }

    private static object Outcome(IntegerType type, ParseStatus status, ulong bits) => status switch
    {
        ParseStatus.Ok => type.Narrow(bits),
        ParseStatus.Format => typeof(FormatException),
        _ => typeof(OverflowException),
    };

    private const string IntegerAlphabet = "0123456789019aAfFgG+- \t\n\v\f\r\0x_\u0663\u00A0";

    private static readonly Gen<string> NumberLike =
        from lead in Gen.String[Gen.Char[" \t"], 0, 2]
        from sign in Gen.OneOf(Gen.Const(""), Gen.Const("-"), Gen.Const("+"))
        from zeros in Gen.String[Gen.Char["0"], 0, 3]
        from digits in Gen.String[Gen.Char["0123456789abcdefABCDEF"], 1, 21]
        from trail in Gen.OneOf(Gen.Const(""), Gen.Const(" "), Gen.Const("\0"), Gen.Const(" \0\0"), Gen.Const("\0 "))
        select lead + sign + zeros + digits + trail;

    private static readonly Gen<string> Boundaries =
        from value in Gen.OneOf(
            Gen.Const("127"), Gen.Const("128"), Gen.Const("-128"), Gen.Const("-129"), Gen.Const("255"), Gen.Const("256"),
            Gen.Const("32767"), Gen.Const("32768"), Gen.Const("-32768"), Gen.Const("-32769"), Gen.Const("65535"), Gen.Const("65536"),
            Gen.Const("2147483647"), Gen.Const("2147483648"), Gen.Const("-2147483648"), Gen.Const("-2147483649"),
            Gen.Const("4294967295"), Gen.Const("4294967296"), Gen.Const("9223372036854775807"), Gen.Const("9223372036854775808"),
            Gen.Const("-9223372036854775808"), Gen.Const("-9223372036854775809"), Gen.Const("18446744073709551615"),
            Gen.Const("18446744073709551616"), Gen.Const("7F"), Gen.Const("80"), Gen.Const("FF"), Gen.Const("100"),
            Gen.Const("FFFF"), Gen.Const("10000"), Gen.Const("FFFFFFFF"), Gen.Const("100000000"),
            Gen.Const("FFFFFFFFFFFFFFFF"), Gen.Const("10000000000000000"), Gen.Const("-0"), Gen.Const("+0"))
        from zeros in Gen.String[Gen.Char["0"], 0, 2]
        select value.StartsWith("-", StringComparison.Ordinal) || value.StartsWith("+", StringComparison.Ordinal) ? value.Substring(0, 1) + zeros + value.Substring(1) : zeros + value;

    private static readonly Gen<(string Source, int Start, int Length)> IntegerInputs =
        from text in Gen.OneOf(Gen.String[Gen.Char[IntegerAlphabet], 0, 25], NumberLike, Boundaries)
        from prefix in Gen.String[Gen.Char["9x -"], 0, 3]
        from suffix in Gen.String[Gen.Char["9x -"], 0, 3]
        select (prefix + text + suffix, prefix.Length, text.Length);

    [Test]
    public void IntegersMatchTheBcl() => IntegerInputs.Sample(c =>
    {
        var view = new Stringlet(c.Source, c.Start, c.Length);
        string text = view.ToString();
        foreach (NumberStyles style in new[] { NumberStyles.Integer, NumberStyles.HexNumber })
        {
            foreach (IntegerType type in Types)
            {
                object expected = type.Bcl(text, style);
                string label = $"{type}({Slice.Escape(text)}, {style})";

                object viaParse = Outcome(() => type.Parse(view, style));
                if (!Equals(expected, viaParse)) throw new InvalidOperationException($"Parse {label}: BCL {expected}, Stringlet {viaParse}");

                (bool ok, long value) = type.Try(view, style);
                bool expectedOk = expected is not Type;
                if (ok != expectedOk || (ok && !Equals(type.Narrow(unchecked((ulong)value)), expected)) || (!ok && value != 0))
                    throw new InvalidOperationException($"TryParse {label}: BCL {expected}, Stringlet {ok}/{value}");

                ParseStatus status = InvariantParser.TryParseInteger(view.AsSpan(), style == NumberStyles.HexNumber, type.Bits, type.Signed, out ulong bits);
                object portable = Outcome(type, status, bits);
                if (!Equals(expected, portable)) throw new InvalidOperationException($"Portable {label}: BCL {expected}, portable {portable}");
            }
        }
    }, iter: 20_000);

    // ---- Examples: GUIDs ----

    private static readonly Guid Sample = new("c9a646d3-9c61-4cb7-bfcd-ee2522c8f633");

    [Test]
    [Arguments("D")]
    [Arguments("N")]
    [Arguments("B")]
    [Arguments("P")]
    [Arguments("X")]
    public async Task EachGuidFormat(string format)
    {
        await Assert.That(((Stringlet)Sample.ToString(format)).ParseGuid()).IsEqualTo(Sample);
        await Assert.That(((Stringlet)(" " + Sample.ToString(format) + " ")).ParseGuid()).IsEqualTo(Sample);
    }

    [Test]
    public async Task InvalidGuid()
    {
        Stringlet s = Sample.ToString("D").Substring(0, 35);
        await Assert.That(s.TryParse(out Guid g)).IsFalse();
        await Assert.That(g).IsEqualTo(Guid.Empty);
        await Assert.That(() => s.ParseGuid()).Throws<FormatException>();
    }

    [Test]
    public async Task NullStateGuid()
    {
        await Assert.That(default(Stringlet).TryParse(out Guid g)).IsFalse();
        await Assert.That(g).IsEqualTo(Guid.Empty);
        await Assert.That(() => default(Stringlet).ParseGuid()).Throws<FormatException>();
    }

    /// <summary>
    /// Modern .NET ignores NUL characters after the last digits of a D-format GUID, but only in its lenient reader, which it
    /// uses when a group has a '+' or "0x". .NET Framework never does.
    /// </summary>
    [Test]
    public void NulsAtTheEndOfAGuidMatchTheBcl()
    {
        foreach (string head in new[] { "6b334ccb-13f1-cddc-017b-964d", "6b334ccb-13f1-cddc-+17b-964d", "6b334ccb-13f1-cddc-0x7b-964d", "6b334ccb-0X1f-cddc-017b-964d", "6b334ccb-13f1-cddc-017b-+64d" })
        {
            foreach (string digits in new[] { "46a54e91", "+6a54e91", "0x6a54e9", "0000000a" })
            {
                for (int from = 0; from <= 8; from++)
                {
                    for (int to = from; to <= 8; to++) // NULs from..to: at the end, in front, in the middle, everywhere, nowhere
                    {
                        string last = digits.Substring(0, from) + new string('\0', to - from) + digits.Substring(to);
                        foreach (string text in new[] { head + last, "{" + head + last + "}", "(" + head + last + ")", head + last + "\0" })
                        {
                            bool expectedOk = Guid.TryParse(text, out Guid expected);
                            bool ok = ((Stringlet)text).TryParse(out Guid actual);
                            bool portableOk = InvariantParser.TryParseGuid(text.AsSpan(), out Guid portable);
                            if (ok != expectedOk || actual != expected || portableOk != expectedOk || portable != expected)
                                throw new InvalidOperationException($"{Slice.Escape(text)}: BCL {expectedOk}/{expected}, Stringlet {ok}/{actual}, portable {portableOk}/{portable}");
                        }
                    }
                }
            }
        }
    }

    // ---- Differential: GUIDs ----

    private const string GuidNoise = "0123456789abcdefABCDEF-{}(),x+ \t\0g\u00A0";

    private static string Mutate(string text, int kind, int position, char c)
    {
        int at = text.Length == 0 ? 0 : position % (text.Length + 1);
        int inside = text.Length == 0 ? 0 : position % text.Length;
        return kind switch
        {
            1 when text.Length > 0 => text.Substring(0, inside) + c + text.Substring(inside + 1),
            2 when text.Length > 0 => text.Remove(inside, 1),
            3 => text.Insert(at, c.ToString()),
            4 => text.Insert(at, (position & 3) switch { 0 => " ", 1 => "\t", 2 => "\u00A0", _ => "\u2028" }),
            5 when text.Length > 0 => text.Substring(0, inside) + (char.IsUpper(text[inside]) ? char.ToLowerInvariant(text[inside]) : char.ToUpperInvariant(text[inside])) + text.Substring(inside + 1),
            6 => text.Insert(at, (position & 1) == 0 ? "+" : "0x"),
            7 => " " + text + "\t",
            _ => text,
        };
    }

    private static readonly Gen<(string Source, int Start, int Length)> GuidInputs =
        from bytes in Gen.Byte.Array[16]
        from format in Gen.OneOf(Gen.Const("D"), Gen.Const("N"), Gen.Const("B"), Gen.Const("P"), Gen.Const("X"))
        from mutations in Gen.Select(Gen.Int[0, 7], Gen.Int[0, 1000], Gen.Char[GuidNoise]).Array[0, 3]
        from prefix in Gen.String[Gen.Char["9x{"], 0, 2]
        from suffix in Gen.String[Gen.Char["9x}"], 0, 2]
        let text = mutations.Aggregate(new Guid(bytes).ToString(format), (t, m) => Mutate(t, m.Item1, m.Item2, m.Item3))
        select (prefix + text + suffix, prefix.Length, text.Length);

    [Test]
    public void GuidsMatchTheBcl() => GuidInputs.Sample(c =>
    {
        var view = new Stringlet(c.Source, c.Start, c.Length);
        string text = view.ToString();
#if NETFRAMEWORK
        bool expectedOk;
        Guid expected;
        try
        {
            expectedOk = Guid.TryParse(text, out expected);
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            // Known .NET Framework difference: its Guid.TryParse throws (FormatException or OverflowException) when one
            // of the X format's eight byte parts has an invalid character or more than 8 digits. Stringlet follows modern
            // .NET, which returns false; the net8.0+ runs check the result.
            view.TryParse(out Guid _);
            return;
        }
#else
        bool expectedOk = Guid.TryParse(text.AsSpan(), out Guid expected);
#endif
        string label = Slice.Escape(text);

        bool ok = view.TryParse(out Guid actual);
        if (ok != expectedOk || actual != expected) throw new InvalidOperationException($"TryParse {label}: BCL {expectedOk}/{expected}, Stringlet {ok}/{actual}");

        object viaParse = Outcome(() => view.ParseGuid());
        object expectedParse = expectedOk ? expected : typeof(FormatException);
        if (!Equals(viaParse, expectedParse)) throw new InvalidOperationException($"ParseGuid {label}: BCL {expectedParse}, Stringlet {viaParse}");

        ok = InvariantParser.TryParseGuid(view.AsSpan(), out actual);
        if (ok != expectedOk || actual != expected) throw new InvalidOperationException($"Portable {label}: BCL {expectedOk}/{expected}, portable {ok}/{actual}");
    }, iter: 20_000);
}
