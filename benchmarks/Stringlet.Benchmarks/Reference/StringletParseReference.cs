using System;
using BenchmarkDotNet.Attributes;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// Parsing numbers and GUIDs from a view: each <c>Parse*</c> member and <c>TryParse</c>, against the type's own
/// <c>Parse</c> on a string holding the same characters. Values have their natural width, so there is no length
/// parameter. On .NET Framework the baseline is the only way <c>string</c> code parses there; a Stringlet slice would
/// first need a <c>Substring</c>, which these numbers leave out.
/// </summary>
[Config(typeof(ReferenceConfig))]
[BenchmarkCategory("Reference", "Stringlet")]
public class StringletParseReference
{
    private string _byte = "", _sbyte = "", _int16 = "", _uint16 = "", _int32 = "", _uint32 = "", _int64 = "", _uint64 = "", _guid = "";
    private Stringlet _byteView, _sbyteView, _int16View, _uint16View, _int32View, _uint32View, _int64View, _uint64View, _guidView;

    [GlobalSetup]
    public void Setup()
    {
        (_byte, _byteView) = Operands("201");
        (_sbyte, _sbyteView) = Operands("-102");
        (_int16, _int16View) = Operands("-23456");
        (_uint16, _uint16View) = Operands("54321");
        (_int32, _int32View) = Operands("-1234567890");
        (_uint32, _uint32View) = Operands("3456789012");
        (_int64, _int64View) = Operands("-1234567890123456789");
        (_uint64, _uint64View) = Operands("12345678901234567890");
        (_guid, _guidView) = Operands("6f9619ff-8b86-d011-b42d-00c04fc964ff");
    }

    private static (string, Stringlet) Operands(string text) => (ReferenceInput.Copy(text), ReferenceInput.View(text));

    [Benchmark] public byte ParseByte_string() => byte.Parse(_byte);
    [Benchmark] public byte ParseByte_Stringlet() => _byteView.ParseByte();
    [Benchmark] public sbyte ParseSByte_string() => sbyte.Parse(_sbyte);
    [Benchmark] public sbyte ParseSByte_Stringlet() => _sbyteView.ParseSByte();
    [Benchmark] public short ParseInt16_string() => short.Parse(_int16);
    [Benchmark] public short ParseInt16_Stringlet() => _int16View.ParseInt16();
    [Benchmark] public ushort ParseUInt16_string() => ushort.Parse(_uint16);
    [Benchmark] public ushort ParseUInt16_Stringlet() => _uint16View.ParseUInt16();
    [Benchmark] public int ParseInt32_string() => int.Parse(_int32);
    [Benchmark] public int ParseInt32_Stringlet() => _int32View.ParseInt32();
    [Benchmark] public uint ParseUInt32_string() => uint.Parse(_uint32);
    [Benchmark] public uint ParseUInt32_Stringlet() => _uint32View.ParseUInt32();
    [Benchmark] public long ParseInt64_string() => long.Parse(_int64);
    [Benchmark] public long ParseInt64_Stringlet() => _int64View.ParseInt64();
    [Benchmark] public ulong ParseUInt64_string() => ulong.Parse(_uint64);
    [Benchmark] public ulong ParseUInt64_Stringlet() => _uint64View.ParseUInt64();
    [Benchmark] public Guid ParseGuid_string() => Guid.Parse(_guid);
    [Benchmark] public Guid ParseGuid_Stringlet() => _guidView.ParseGuid();

    [Benchmark] public int TryParse_string() => int.TryParse(_int32, out int value) ? value : 0;
    [Benchmark] public int TryParse_Stringlet() => _int32View.TryParse(out int value) ? value : 0;
}
