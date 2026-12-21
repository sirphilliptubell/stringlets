using System;
using System.Globalization;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks;

/// <summary>
/// Parsing a slice (spec: number-parsing): <c>int.Parse(s.ToString())</c>, the only option on .NET Framework before
/// Stringlet's members; the BCL span overload; <c>s.TryParse(...)</c>, which delegates to it on net6.0+; and the
/// portable parser that the netstandard2.0 build uses, called directly.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class ParsingBenchmarks
{
    private static readonly NumberFormatInfo Inv = NumberFormatInfo.InvariantInfo;

    private Stringlet _short;
    private Stringlet _long;
    private Stringlet _hex;
    private Stringlet _guid;

    [GlobalSetup]
    public void Setup()
    {
        const string source = "id=42;total=-1234567890;mask=0x7FFFFFFFFFFFFFFF;key=c9a646d3-9c61-4cb7-bfcd-ee2522c8f633;";
        _short = Slice(source, "42");
        _long = Slice(source, "-1234567890");
        _hex = Slice(source, "7FFFFFFFFFFFFFFF");
        _guid = Slice(source, "c9a646d3-9c61-4cb7-bfcd-ee2522c8f633");
    }

    private static Stringlet Slice(string source, string value) => new(source, source.IndexOf(value, StringComparison.Ordinal), value.Length);

    // ---- int, 2 digits ----

    [Benchmark(Baseline = true), BenchmarkCategory("int, 2 digits")]
    public int Short_ToString() => int.Parse(_short.ToString(), NumberStyles.Integer, Inv);

    [Benchmark, BenchmarkCategory("int, 2 digits")]
    public int Short_BclSpan() => int.Parse(_short.AsSpan(), NumberStyles.Integer, Inv);

    [Benchmark, BenchmarkCategory("int, 2 digits")]
    public int Short_Stringlet() => _short.TryParse(out int n) ? n : -1;

    [Benchmark, BenchmarkCategory("int, 2 digits")]
    public int Short_Portable() => (int)InvariantParser.ParseInteger(_short.AsSpan(), false, 32, true, "Int32");

    // ---- int, 11 characters ----

    [Benchmark(Baseline = true), BenchmarkCategory("int, 11 chars")]
    public int Long_ToString() => int.Parse(_long.ToString(), NumberStyles.Integer, Inv);

    [Benchmark, BenchmarkCategory("int, 11 chars")]
    public int Long_BclSpan() => int.Parse(_long.AsSpan(), NumberStyles.Integer, Inv);

    [Benchmark, BenchmarkCategory("int, 11 chars")]
    public int Long_Stringlet() => _long.TryParse(out int n) ? n : -1;

    [Benchmark, BenchmarkCategory("int, 11 chars")]
    public int Long_Portable() => (int)InvariantParser.ParseInteger(_long.AsSpan(), false, 32, true, "Int32");

    // ---- ulong, 16 hex digits ----

    [Benchmark(Baseline = true), BenchmarkCategory("ulong, hex")]
    public ulong Hex_ToString() => ulong.Parse(_hex.ToString(), NumberStyles.HexNumber, Inv);

    [Benchmark, BenchmarkCategory("ulong, hex")]
    public ulong Hex_BclSpan() => ulong.Parse(_hex.AsSpan(), NumberStyles.HexNumber, Inv);

    [Benchmark, BenchmarkCategory("ulong, hex")]
    public ulong Hex_Stringlet() => _hex.TryParse(NumberStyles.HexNumber, out ulong n) ? n : 0;

    [Benchmark, BenchmarkCategory("ulong, hex")]
    public ulong Hex_Portable() => InvariantParser.ParseInteger(_hex.AsSpan(), true, 64, false, "UInt64");

    // ---- Guid, D format ----

    [Benchmark(Baseline = true), BenchmarkCategory("Guid")]
    public Guid Guid_ToString() => Guid.Parse(_guid.ToString());

    [Benchmark, BenchmarkCategory("Guid")]
    public Guid Guid_BclSpan() => Guid.Parse(_guid.AsSpan());

    [Benchmark, BenchmarkCategory("Guid")]
    public Guid Guid_Stringlet() => _guid.TryParse(out Guid g) ? g : Guid.Empty;

    [Benchmark, BenchmarkCategory("Guid")]
    public Guid Guid_Portable() => InvariantParser.TryParseGuid(_guid.AsSpan(), out Guid g) ? g : Guid.Empty;
}
