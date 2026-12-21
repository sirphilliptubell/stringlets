using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

/// <summary>
/// Model-based fidelity (spec: stringlet-builder, "Exact behavioural fidelity with StringBuilder"): random sequences of
/// operations run against <see cref="StringBuilder"/> and the Stringlet builders, which must agree after every step on
/// text, length, returned values and exceptions.
/// </summary>
public class BuilderFidelityTests
{
    [Test]
    public async Task StringletBuilderMatchesStringBuilder()
    {
        BuilderOps.Sequences.Sample(ops => BuilderOps.Run(ops), iter: 3000);
        await Task.CompletedTask;
    }

    [Test]
    public async Task StringletBuilderMatchesStringBuilderInCultures()
    {
        Diff.InCultures(() => BuilderOps.Sequences.Sample(ops => BuilderOps.Run(ops), iter: 300));
        await Task.CompletedTask;
    }
}

/// <summary>One operation, applied to the <see cref="StringBuilder"/> oracle and to each builder under test.</summary>
internal sealed class BuilderOp
{
    public BuilderOp(string name, Func<StringBuilder, object?> oracle, Func<StringletBuilder, object?> builder)
    {
        Name = name;
        Oracle = oracle;
        Builder = builder;
    }

    public string Name { get; }

    /// <summary>Applies the operation to the oracle; returns an observed value, or null for a mutation.</summary>
    public Func<StringBuilder, object?> Oracle { get; }

    public Func<StringletBuilder, object?> Builder { get; }

    public override string ToString() => Name;
}

internal static class BuilderOps
{
    private static readonly Gen<string> Source = Gen.String[Inputs.Char, 0, 120];

    /// <summary>Pieces of a larger string, often longer than the copy threshold so both storage paths run.</summary>
    private static readonly Gen<Slice> Piece =
        Source.SelectMany(src => Gen.Int[0, src.Length].SelectMany(a => Gen.Int[0, src.Length - a].Select(n => new Slice(src, a, n))));

    private static readonly Gen<int> Index = Gen.Int[-2, 150];

    private static readonly Gen<int> Count = Gen.Int[-1, 40];

    private static readonly Gen<char> Char = Inputs.Char;

    private static readonly Gen<string?> Needle = Gen.Frequency(
        (8, Inputs.ShortText.Select(s => (string?)s)),
        (1, Gen.Const((string?)null)));

    private static readonly string[] Formats = { "{0}-{1,5}", "<{0:X}>", "{1,-4}|{0}", "bad {0", "{{{0}}}{1}" };

    private static BuilderOp Op(string name, Func<StringBuilder, object?> oracle, Func<StringletBuilder, object?> builder) =>
        new(name, oracle, builder);

    private static BuilderOp Mutation(string name, Action<StringBuilder> oracle, Action<StringletBuilder> builder) =>
        Op(name, sb => { oracle(sb); return null; }, b => { builder(b); return null; });

    /// <summary>Pieces with case pairs, including supplementary-plane letters, long enough to cross chunk boundaries.</summary>
    private static readonly Gen<Slice> CasingPiece =
        Gen.String[CasingOracle.Char, 0, 120].SelectMany(src => Gen.Int[0, src.Length].SelectMany(a => Gen.Int[0, src.Length - a].Select(n => new Slice(src, a, n))));

    private static readonly Gen<BuilderOp> Appends = Gen.OneOf(
        Piece.Select(p => Mutation($"Append(string {p})", sb => sb.Append(p.Str), b => b.Append(p.Str))),
        Piece.Select(p => Mutation($"Append(Stringlet {p})", sb => sb.Append(p.Str), b => b.Append(p.View))),
        Piece.Select(p => Mutation($"Append(ReadOnlyMemory {p})", sb => sb.Append(p.Str), b => b.Append(p.Source.AsMemory(p.Start, p.Length)))),
        Piece.Select(p => Mutation($"Append(span {p})", sb => sb.Append(p.Str), b => b.Append(p.Str.AsSpan()))),
        Piece.Select(p => Mutation($"Append(char[] {p})", sb => sb.Append(p.Str.ToCharArray()), b => b.Append(p.Str.ToCharArray()))),
        Piece.Select(p => Mutation($"AppendLine(string {p})", sb => sb.AppendLine(p.Str), b => b.AppendLine(p.Str))),
        Piece.Select(p => Mutation($"AppendLine(Stringlet {p})", sb => sb.AppendLine(p.Str), b => b.AppendLine(p.View))),
        Gen.Const(Mutation("AppendLine()", sb => sb.AppendLine(), b => b.AppendLine())),
        Gen.Const(Mutation("Append((string)null)", sb => sb.Append((string?)null), b => b.Append((string?)null))),
        Gen.Select(Piece, Index, Count).Select((p, i, n) => Mutation($"Append(string {p}, {i}, {n})", sb => sb.Append(p.Source, i, n), b => b.Append(p.Source, i, n))),
        Gen.Select(Piece, Index, Count).Select((p, i, n) => Mutation($"Append(Stringlet {p}, {i}, {n})", sb => sb.Append(p.Str, i, n), b => b.Append(p.View, i, n))),
        Gen.Select(Piece, Index, Count).Select((p, i, n) => Mutation($"Append(char[] {p}, {i}, {n})", sb => sb.Append(p.Str.ToCharArray(), i, n), b => b.Append(p.Str.ToCharArray(), i, n))),
        Gen.Select(Index, Count).Select((i, n) => Mutation($"Append((char[])null, {i}, {n})", sb => sb.Append((char[]?)null, i, n), b => b.Append((char[]?)null, i, n))),
        Char.Select(c => Mutation($"Append('{c}')", sb => sb.Append(c), b => b.Append(c))),
        Gen.Select(Char, Count).Select((c, n) => Mutation($"Append('{c}', {n})", sb => sb.Append(c, n), b => b.Append(c, n))),
#if !NETFRAMEWORK
        Gen.Select(Piece, Index, Count).Select((p, i, n) => Mutation($"Append(StringBuilder {p}, {i}, {n})", sb => sb.Append(new StringBuilder(p.Str), i, n), b => b.Append(new StringBuilder(p.Str), i, n))),
        Gen.Select(Index, Count).Select((i, n) => Mutation($"Append(itself, {i}, {n})", sb => sb.Append(sb, i, n), b => b.Append(b, i, n))),
#endif
        Piece.Select(p => Mutation($"Append(StringBuilder {p})", sb => sb.Append(new StringBuilder(p.Str)), b => b.Append(new StringBuilder(p.Str)))),
        Gen.Const(Mutation("Append(itself)", sb => sb.Append(sb), b => b.Append(b))),
        Gen.Select(CasingPiece, CasingOracle.Values).Select((p, c) => Mutation($"Append(string {p}, Casing.{c})", sb => sb.Append(CasingOracle.Apply(p.Str, c)), b => b.Append(p.Str, c))),
        Gen.Select(CasingPiece, CasingOracle.Values).Select((p, c) => Mutation($"Append(Stringlet {p}, Casing.{c})", sb => sb.Append(CasingOracle.Apply(p.Str, c)), b => b.Append(p.View, c))),
        CasingOracle.Values.Select(c => Mutation($"Append((string)null, Casing.{c})", sb => sb.Append((string?)null), b => b.Append((string?)null, c))));

    private static readonly Gen<BuilderOp> Values = Gen.OneOf(
        Gen.Int.Select(v => Mutation($"Append(int {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Long.Select(v => Mutation($"Append(long {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Double.Select(v => Mutation($"Append(double {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Float.Select(v => Mutation($"Append(float {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Decimal.Select(v => Mutation($"Append(decimal {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Byte.Select(v => Mutation($"Append(byte {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Bool.Select(v => Mutation($"Append(bool {v})", sb => sb.Append(v), b => b.Append(v))),
        Gen.Int.Select(v => Mutation($"Append(object int {v})", sb => sb.Append((object)v), b => b.Append((object)v))),
        Piece.Select(p => Mutation($"Append(object Stringlet {p})", sb => sb.Append((object)p.Str), b => b.Append((object)p.View))),
        Gen.Const(Mutation("Append((object)null)", sb => sb.Append((object?)null), b => b.Append((object?)null))));

    private static readonly Gen<BuilderOp> Formatting = Gen.OneOf(
        Gen.Select(Gen.Int[0, Formats.Length - 1], Gen.Int, Piece).Select((f, v, p) => Mutation(
            $"AppendFormat(\"{Formats[f]}\", {v}, {p})",
            sb => sb.AppendFormat(Formats[f], v, p.Str),
            b => b.AppendFormat(Formats[f], v, p.View))),
        Gen.Select(Gen.Int[0, Formats.Length - 1], Gen.Int, Piece).Select((f, v, p) => Mutation(
            $"AppendFormat(invariant, \"{Formats[f]}\", {v}, {p})",
            sb => sb.AppendFormat(CultureInfo.InvariantCulture, Formats[f], v, p.Str),
            b => b.AppendFormat(CultureInfo.InvariantCulture, (Stringlet)Formats[f], v, p.View))),
        Gen.Select(Gen.Int, Piece, Gen.Double).Select((v, p, d) => Mutation(
            $"Append($\"[{{{v}}}|{{{p},-8}}|{{{d}:F2}}|{{{v},6:X}}]\")",
            sb => sb.Append($"[{v}|{p.Str,-8}|{d:F2}|{v,6:X}]"),
            b => b.Append($"[{v}|{p.View,-8}|{d:F2}|{v,6:X}]"))),
        Gen.Select(Gen.Int, Piece).Select((v, p) => Mutation(
            $"AppendLine(invariant, $\"{{{p}}}={{{v},5}}\")",
            sb => sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}={1,5}", p.Str, v)),
            b => b.AppendLine(CultureInfo.InvariantCulture, $"{p.View}={v,5}"))),
        Gen.Select(Piece, Piece, Piece).Select((x, y, z) => Mutation(
            $"AppendJoin(\", \", {x}, {y}, {z})",
            sb => sb.Append(string.Join(", ", x.Str, y.Str, z.Str)),
            b => b.AppendJoin(", ", x.View, y.View, z.View))),
        Gen.Select(Piece, Gen.Int).Select((x, v) => Mutation(
            $"AppendJoin(';', {{ {x}, null, {v} }})",
            sb => sb.Append(string.Join(";", new object?[] { x.Str, null, v })),
            b => b.AppendJoin(';', new object?[] { x.View, null, v }))),
        Gen.Select(Piece, Piece).Select((x, y) => Mutation(
            $"AppendJoin(Stringlet {x}, IEnumerable<Stringlet> {{ {y}, {y} }})",
            sb => sb.Append(string.Join(x.Str, new[] { y.Str, y.Str })),
            b => b.AppendJoin(x.View, new List<Stringlet> { y.View, y.View }))));

    private static readonly Gen<BuilderOp> Inserts = Gen.OneOf(
        Gen.Select(Index, Piece).Select((i, p) => Mutation($"Insert({i}, string {p})", sb => sb.Insert(i, p.Str), b => b.Insert(i, p.Str))),
        Gen.Select(Index, Piece).Select((i, p) => Mutation($"Insert({i}, Stringlet {p})", sb => sb.Insert(i, p.Str), b => b.Insert(i, p.View))),
        Gen.Select(Index, Piece, Gen.Int[-1, 3]).Select((i, p, n) => Mutation($"Insert({i}, string {p}, {n})", sb => sb.Insert(i, p.Str, n), b => b.Insert(i, p.Str, n))),
        Gen.Select(Index, Piece, Gen.Int[-1, 3]).Select((i, p, n) => Mutation($"Insert({i}, Stringlet {p}, {n})", sb => sb.Insert(i, p.Str, n), b => b.Insert(i, p.View, n))),
        Gen.Select(Index, Char).Select((i, c) => Mutation($"Insert({i}, '{c}')", sb => sb.Insert(i, c), b => b.Insert(i, c))),
        Gen.Select(Index, Gen.Int).Select((i, v) => Mutation($"Insert({i}, int {v})", sb => sb.Insert(i, v), b => b.Insert(i, v))),
        Gen.Select(Index, Gen.Double).Select((i, v) => Mutation($"Insert({i}, double {v})", sb => sb.Insert(i, v), b => b.Insert(i, v))),
        Gen.Select(Index, Gen.Bool).Select((i, v) => Mutation($"Insert({i}, bool {v})", sb => sb.Insert(i, v), b => b.Insert(i, v))),
        Gen.Select(Index, Piece).Select((i, p) => Mutation($"Insert({i}, object Stringlet {p})", sb => sb.Insert(i, (object)p.Str), b => b.Insert(i, (object)p.View))),
        Gen.Select(Index, Piece).Select((i, p) => Mutation($"Insert({i}, char[] {p})", sb => sb.Insert(i, p.Str.ToCharArray()), b => b.Insert(i, p.Str.ToCharArray()))),
        Gen.Select(Index, Piece).Select((i, p) => Mutation($"Insert({i}, span {p})", sb => sb.Insert(i, p.Str), b => b.Insert(i, p.Str.AsSpan()))),
        Gen.Select(Index, Piece, Index, Count).Select((i, p, s, n) => Mutation($"Insert({i}, char[] {p}, {s}, {n})", sb => sb.Insert(i, p.Str.ToCharArray(), s, n), b => b.Insert(i, p.Str.ToCharArray(), s, n))),
        Gen.Select(Index, CasingPiece, CasingOracle.Values).Select((i, p, c) => Mutation($"Insert({i}, string {p}, Casing.{c})", sb => sb.Insert(i, CasingOracle.Apply(p.Str, c)), b => b.Insert(i, p.Str, c))),
        Gen.Select(Index, CasingPiece, CasingOracle.Values).Select((i, p, c) => Mutation($"Insert({i}, Stringlet {p}, Casing.{c})", sb => sb.Insert(i, CasingOracle.Apply(p.Str, c)), b => b.Insert(i, p.View, c))));

    private static readonly Gen<BuilderOp> Edits = Gen.OneOf(
        Gen.Select(Index, Count).Select((s, n) => Mutation($"Remove({s}, {n})", sb => sb.Remove(s, n), b => b.Remove(s, n))),
        Gen.Select(Char, Char).Select((x, y) => Mutation($"Replace('{x}', '{y}')", sb => sb.Replace(x, y), b => b.Replace(x, y))),
        Gen.Select(Char, Char, Index, Count).Select((x, y, s, n) => Mutation($"Replace('{x}', '{y}', {s}, {n})", sb => sb.Replace(x, y, s, n), b => b.Replace(x, y, s, n))),
        Gen.Select(Needle, Piece).Select((o, p) => Mutation($"Replace({Slice.Escape(o)}, string {p})", sb => sb.Replace(o!, p.Str), b => b.Replace(o!, p.Str))),
        Gen.Select(Needle, Piece).Select((o, p) => Mutation($"Replace({Slice.Escape(o)}, Stringlet {p})", sb => sb.Replace(o!, p.Str), b => b.Replace((Stringlet)o, p.View))),
        Needle.Select(o => Mutation($"Replace({Slice.Escape(o)}, null)", sb => sb.Replace(o!, null), b => b.Replace(o!, null))),
        Gen.Select(Needle, Piece, Index, Count).Select((o, p, s, n) => Mutation($"Replace({Slice.Escape(o)}, {p}, {s}, {n})", sb => sb.Replace(o!, p.Str, s, n), b => b.Replace(o!, p.Str, s, n))),
        Gen.Select(Inputs.ShortText, Piece, Index, Count).Select((o, p, s, n) => Mutation($"Replace(span {Slice.Escape(o)}, span {p}, {s}, {n})", sb => sb.Replace(o, p.Str, s, n), b => b.Replace(o.AsSpan(), p.Str.AsSpan(), s, n))),
        Gen.Select(Index, Char).Select((i, c) => Mutation($"[{i}] = '{c}'", sb => sb[i] = c, b => b[i] = c)),
        Gen.Int[-1, 200].Select(n => Mutation($"Length = {n}", sb => sb.Length = n, b => b.Length = n)),
        Gen.Const(Mutation("Clear()", sb => sb.Clear(), b => b.Clear())),
        Gen.Int[-1, 300].Select(n => Mutation($"Capacity = {n}", sb => sb.Capacity = n, b => b.Capacity = n)),
        Gen.Int[-1, 300].Select(n => Mutation($"EnsureCapacity({n})", sb => sb.EnsureCapacity(n), b => b.EnsureCapacity(n))));

    private static readonly Gen<BuilderOp> Reads = Gen.OneOf(
        Index.Select(i => Op($"this[{i}]", sb => sb[i], b => b[i])),
        Gen.Select(Index, Count).Select((s, n) => Op($"ToString({s}, {n})", sb => sb.ToString(s, n), b => b.ToString(s, n))),
        Gen.Select(Index, Count).Select((s, n) => Op($"ToStringlet({s}, {n})", sb => sb.ToString(s, n), b => b.ToStringlet(s, n).ToString())),
        Gen.Select(Index, Gen.Int[-1, 5], Count).Select((s, d, n) => Op($"CopyTo({s}, char[50], {d}, {n})", sb =>
        {
            var destination = new char[50];
            sb.CopyTo(s, destination, d, n);
            return new string(destination);
        }, b =>
        {
            var destination = new char[50];
            b.CopyTo(s, destination, d, n);
            return new string(destination);
        })),
        Gen.Const(Op("Equals(copy)", sb => ContentEquals(sb, new StringBuilder(sb.ToString())), b => b.Equals(new StringletBuilder(b.ToString())))),
        Piece.Select(p => Op($"Equals(copy + {p})", sb => ContentEquals(sb, new StringBuilder(sb.ToString()).Append(p.Str)), b => b.Equals(new StringletBuilder(b.ToString()).Append(p.View)))));

    /// <summary>.NET Core's StringBuilder.Equals compares content only; .NET Framework's also compared capacity.</summary>
    private static bool ContentEquals(StringBuilder a, StringBuilder b) =>
#if NETFRAMEWORK
        a.ToString() == b.ToString();
#else
        a.Equals(b);
#endif

    private static readonly Gen<StringComparison> Comparison = Gen.OneOf(Gen.Const(StringComparison.Ordinal), Gen.Const(StringComparison.OrdinalIgnoreCase));

    // Search members, against the string members of the oracle's text (.NET 11 semantics; see BuilderSearchTests).
    private static readonly Gen<BuilderOp> Searches = Gen.OneOf(
        Gen.Select(Needle, Index, Comparison).Select((v, i, c) => Op($"IndexOf({Slice.Escape(v)}, {i}, {c})", sb => sb.ToString().IndexOf(v!, i, c), b => b.IndexOf(v, i, c))),
        Gen.Select(Needle, Index, Comparison).Select((v, i, c) => Op($"LastIndexOf({Slice.Escape(v)}, {i}, {c})", sb => BuilderSearchTests.ModelLastIndexOf(sb.ToString(), v!, i, c), b => b.LastIndexOf(v, i, c))),
        Gen.Select(Needle, Comparison).Select((v, c) => Op($"Contains({Slice.Escape(v)}, {c})", sb => sb.ToString().IndexOf(v!, c) >= 0, b => b.Contains(v, c))),
        Gen.Select(Needle, Comparison).Select((v, c) => Op($"StartsWith({Slice.Escape(v)}, {c})", sb => sb.ToString().StartsWith(v!, c), b => b.StartsWith(v, c))),
        Gen.Select(Needle, Comparison).Select((v, c) => Op($"EndsWith({Slice.Escape(v)}, {c})", sb => sb.ToString().EndsWith(v!, c), b => b.EndsWith(v, c))),
        Comparison.Select(c => Op($"Equals(upper text, {c})", sb => string.Equals(sb.ToString(), sb.ToString().ToUpperInvariant(), c), b => b.Equals(b.ToString().ToUpperInvariant(), c))),
        Gen.Select(Char, Index).Select((ch, i) => Op($"IndexOf('{ch}', {i})", sb => sb.ToString().IndexOf(ch, i), b => b.IndexOf(ch, i))),
        Gen.Select(Char, Index).Select((ch, i) => Op($"LastIndexOf('{ch}', {i})", sb => sb.ToString().LastIndexOf(ch, i), b => b.LastIndexOf(ch, i))),
        Gen.Select(Needle, Piece, Comparison).Select((o, p, c) => Mutation($"Replace({Slice.Escape(o)}, {p}, {c})",
            sb => { string r = BuilderSearchTests.ModelReplace(sb.ToString(), o!, p.Str, 0, sb.Length, c); sb.Clear().Append(r); },
            b => b.Replace(o, p.View, c))));

#if NET11_0_OR_GREATER
    private static readonly Gen<int> RuneValue = Gen.OneOf(Gen.Int[0, 0xD7FF], Gen.Int[0x10000, 0x10FFFF], Gen.Const(0x1F600), Gen.Const((int)'a'));

    private static readonly Gen<BuilderOp> Runes = Gen.OneOf(
        RuneValue.Select(v => Mutation($"Append(Rune {v:X})", sb => sb.Append(new Rune(v)), b => b.Append(new Rune(v)))),
        Gen.Select(Index, RuneValue).Select((i, v) => Mutation($"Insert({i}, Rune {v:X})", sb => sb.Insert(i, new Rune(v)), b => b.Insert(i, new Rune(v)))),
        Gen.Select(RuneValue, RuneValue).Select((x, y) => Mutation($"Replace(Rune {x:X}, Rune {y:X})", sb => sb.Replace(new Rune(x), new Rune(y)), b => b.Replace(new Rune(x), new Rune(y)))),
        Gen.Select(RuneValue, RuneValue, Index, Count).Select((x, y, s, n) => Mutation($"Replace(Rune {x:X}, Rune {y:X}, {s}, {n})", sb => sb.Replace(new Rune(x), new Rune(y), s, n), b => b.Replace(new Rune(x), new Rune(y), s, n))),
        Index.Select(i => Op($"GetRuneAt({i})", sb => sb.GetRuneAt(i), b => b.GetRuneAt(i))),
        Index.Select(i => Op($"TryGetRuneAt({i})", sb => sb.TryGetRuneAt(i, out Rune r) ? r : (object)"false", b => b.TryGetRuneAt(i, out Rune r) ? r : (object)"false")),
        Gen.Const(Mutation("x = MoveChunks(this); Append(x); Append(x)",
            sb => { StringBuilder x = StringBuilder.MoveChunks(sb); sb.Append(x).Append(x); },
            b => { StringletBuilder x = StringletBuilder.MoveChunks(b); b.Append(x).Append(x); })),
        Gen.Const(Op("EnumerateRunes()", sb => string.Join(",", sb.EnumerateRunes().Select(r => r.Value)), b => string.Join(",", b.EnumerateRunes().Select(r => r.Value)))));

    private static readonly Gen<BuilderOp> Any = Gen.Frequency((6, Appends), (3, Values), (3, Formatting), (4, Inserts), (6, Edits), (3, Reads), (2, Runes), (3, Searches));
#else
    private static readonly Gen<BuilderOp> Any = Gen.Frequency((6, Appends), (3, Values), (3, Formatting), (4, Inserts), (6, Edits), (3, Reads), (3, Searches));
#endif

    public static readonly Gen<List<BuilderOp>> Sequences = Any.List[1, 40];

    public static void Run(List<BuilderOp> ops)
    {
        var oracle = new StringBuilder();
        var builder = new StringletBuilder();
        for (int step = 0; step < ops.Count; step++)
        {
            BuilderOp op = ops[step];
            string expected = Outcome(() => op.Oracle(oracle));
            string actual = Outcome(() => op.Builder(builder));
            if (!SameOutcome(expected, actual)) Fail(ops, step, $"outcome: StringBuilder {expected}, StringletBuilder {actual}");
            string text = oracle.ToString();
            if (builder.ToString() != text) Fail(ops, step, $"text: StringBuilder {Slice.Escape(text)}, StringletBuilder {Slice.Escape(builder.ToString())}");
            if (builder.Length != oracle.Length) Fail(ops, step, $"length: {oracle.Length} vs {builder.Length}");
            if (builder.Capacity < builder.Length) Fail(ops, step, "Capacity < Length");
            if (builder.ToStringlet().ToString() != text) Fail(ops, step, "ToStringlet differs");
            var chunks = new StringBuilder();
            foreach (ReadOnlyMemory<char> chunk in builder.GetChunks()) chunks.Append(chunk.ToArray());
            if (chunks.ToString() != text) Fail(ops, step, "GetChunks differs");
            if (!builder.Equals(text.AsSpan())) Fail(ops, step, "Equals(span) is false");
        }
    }

    /// <summary>
    /// The builders mirror .NET 11's <see cref="StringBuilder"/>, whose argument checks run in a different order than
    /// older runtimes' (a call with two bad arguments names a different one). Before .NET 10 the oracle only has to
    /// throw when the builder throws; from .NET 10 the exception type and parameter name must match too.
    /// </summary>
    internal static bool SameOutcome(string expected, string actual)
    {
#if NET10_0_OR_GREATER
        return expected == actual;
#else
        static bool Threw(string outcome) => !outcome.StartsWith("ok", StringComparison.Ordinal) && !outcome.StartsWith("value ", StringComparison.Ordinal);
        return expected == actual || (Threw(expected) && Threw(actual));
#endif
    }

    /// <summary>The value returned, or the exception's type and parameter name (messages are not compared).</summary>
    private static string Outcome(Func<object?> action)
    {
        try
        {
            object? value = action();
            return value switch
            {
                null => "ok",
                string s => "value " + Slice.Escape(s),
                _ => "value " + Convert.ToString(value, CultureInfo.InvariantCulture),
            };
        }
        catch (ArgumentException e)
        {
            return $"{e.GetType().Name}({e.ParamName})";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    private static void Fail(List<BuilderOp> ops, int step, string what) =>
        throw new DiffException($"after step {step} ({ops[step]}): {what}{Environment.NewLine}  sequence: {string.Join(" ; ", ops.Take(step + 1))}");
}

/// <summary>Applies an operation to a <see cref="ValueStringletBuilder"/> (a ref struct, so it can't be a generic argument).</summary>
internal delegate object? ValueBuilderAction(ref ValueStringletBuilder builder);

internal sealed class ValueBuilderOp
{
    public ValueBuilderOp(string name, Func<StringBuilder, object?> oracle, ValueBuilderAction builder)
    {
        Name = name;
        Oracle = oracle;
        Builder = builder;
    }

    public string Name { get; }

    public Func<StringBuilder, object?> Oracle { get; }

    public ValueBuilderAction Builder { get; }

    public override string ToString() => Name;
}

/// <summary>Model-based fidelity for <see cref="ValueStringletBuilder"/>, starting in a small stack buffer so growth runs often.</summary>
public class ValueBuilderFidelityTests
{
    private static readonly Gen<string> Source = Gen.String[Inputs.Char, 0, 60];

    private static readonly Gen<Slice> Piece =
        Source.SelectMany(src => Gen.Int[0, src.Length].SelectMany(a => Gen.Int[0, src.Length - a].Select(n => new Slice(src, a, n))));

    private static readonly Gen<int> Index = Gen.Int[-2, 100];

    private static readonly Gen<int> Count = Gen.Int[-1, 30];

    private static readonly Gen<string?> Needle = Gen.Frequency((8, Inputs.ShortText.Select(s => (string?)s)), (1, Gen.Const((string?)null)));

    private static readonly Gen<StringComparison> Comparison = Gen.OneOf(Gen.Const(StringComparison.Ordinal), Gen.Const(StringComparison.OrdinalIgnoreCase));

    private static ValueBuilderOp Mutation(string name, Action<StringBuilder> oracle, ValueBuilderAction builder) =>
        new(name, sb => { oracle(sb); return null; }, builder);

    private static readonly Gen<ValueBuilderOp> Any = Gen.OneOf(
        Piece.Select(p => Mutation($"Append(string {p})", sb => sb.Append(p.Str), (ref ValueStringletBuilder b) => { b.Append(p.Str); return null; })),
        Piece.Select(p => Mutation($"Append(Stringlet {p})", sb => sb.Append(p.Str), (ref ValueStringletBuilder b) => { b.Append(p.View); return null; })),
        Gen.Select(Piece, Index, Count).Select((p, i, n) => Mutation($"Append(Stringlet {p}, {i}, {n})", sb => sb.Append(p.Str, i, n), (ref ValueStringletBuilder b) => { b.Append(p.View, i, n); return null; })),
        Inputs.Char.Select(c => Mutation($"Append('{c}')", sb => sb.Append(c), (ref ValueStringletBuilder b) => { b.Append(c); return null; })),
        Gen.Select(Inputs.Char, Count).Select((c, n) => Mutation($"Append('{c}', {n})", sb => sb.Append(c, n), (ref ValueStringletBuilder b) => { b.Append(c, n); return null; })),
        Gen.Int.Select(v => Mutation($"Append(int {v})", sb => sb.Append(v), (ref ValueStringletBuilder b) => { b.Append(v); return null; })),
        Gen.Double.Select(v => Mutation($"Append(double {v})", sb => sb.Append(v), (ref ValueStringletBuilder b) => { b.Append(v); return null; })),
        Gen.Bool.Select(v => Mutation($"Append(bool {v})", sb => sb.Append(v), (ref ValueStringletBuilder b) => { b.Append(v); return null; })),
        Piece.Select(p => Mutation($"AppendLine({p})", sb => sb.AppendLine(p.Str), (ref ValueStringletBuilder b) => { b.AppendLine(p.View); return null; })),
        Gen.Select(Gen.Int, Piece, Gen.Double).Select((v, p, d) => Mutation(
            $"Append($\"[{{{v}}}|{{{p},-8}}|{{{d}:F2}}|{{{v},6:X}}]\")",
            sb => sb.Append($"[{v}|{p.Str,-8}|{d:F2}|{v,6:X}]"),
            (ref ValueStringletBuilder b) => { b.Append($"[{v}|{p.View,-8}|{d:F2}|{v,6:X}]"); return null; })),
        Gen.Select(Gen.Int, Piece).Select((v, p) => Mutation(
            $"AppendFormat(\"{{0}}-{{1,5}}\", {v}, {p})",
            sb => sb.AppendFormat("{0}-{1,5}", v, p.Str),
            (ref ValueStringletBuilder b) => { b.AppendFormat("{0}-{1,5}", v, p.View); return null; })),
        Gen.Select(Piece, Piece).Select((x, y) => Mutation(
            $"AppendJoin(\", \", {x}, {y})",
            sb => sb.Append(string.Join(", ", x.Str, y.Str)),
            (ref ValueStringletBuilder b) => { b.AppendJoin(", ", x.View, y.View); return null; })),
        Gen.Select(Index, Piece).Select((i, p) => Mutation($"Insert({i}, {p})", sb => sb.Insert(i, p.Str), (ref ValueStringletBuilder b) => { b.Insert(i, p.View); return null; })),
        Gen.Select(Piece, CasingOracle.Values).Select((p, c) => Mutation($"Append(Stringlet {p}, Casing.{c})", sb => sb.Append(CasingOracle.Apply(p.Str, c)), (ref ValueStringletBuilder b) => { b.Append(p.View, c); return null; })),
        Gen.Select(Piece, CasingOracle.Values).Select((p, c) => Mutation($"Append(string {p}, Casing.{c})", sb => sb.Append(CasingOracle.Apply(p.Str, c)), (ref ValueStringletBuilder b) => { b.Append(p.Str, c); return null; })),
        Gen.Select(Index, Piece, CasingOracle.Values).Select((i, p, c) => Mutation($"Insert({i}, {p}, Casing.{c})", sb => sb.Insert(i, CasingOracle.Apply(p.Str, c)), (ref ValueStringletBuilder b) => { b.Insert(i, p.View, c); return null; })),
        Gen.Select(Index, Piece, CasingOracle.Values).Select((i, p, c) => Mutation($"Insert({i}, string {p}, Casing.{c})", sb => sb.Insert(i, CasingOracle.Apply(p.Str, c)), (ref ValueStringletBuilder b) => { b.Insert(i, p.Str, c); return null; })),
        Gen.Select(Index, Piece, Gen.Int[-1, 3]).Select((i, p, n) => Mutation($"Insert({i}, {p}, {n})", sb => sb.Insert(i, p.Str, n), (ref ValueStringletBuilder b) => { b.Insert(i, p.Str, n); return null; })),
        Gen.Select(Index, Gen.Int).Select((i, v) => Mutation($"Insert({i}, int {v})", sb => sb.Insert(i, v), (ref ValueStringletBuilder b) => { b.Insert(i, v); return null; })),
        Gen.Select(Index, Count).Select((s, n) => Mutation($"Remove({s}, {n})", sb => sb.Remove(s, n), (ref ValueStringletBuilder b) => { b.Remove(s, n); return null; })),
        Gen.Select(Inputs.Char, Inputs.Char, Index, Count).Select((x, y, s, n) => Mutation($"Replace('{x}', '{y}', {s}, {n})", sb => sb.Replace(x, y, s, n), (ref ValueStringletBuilder b) => { b.Replace(x, y, s, n); return null; })),
        Gen.Select(Inputs.ShortText, Piece).Select((o, p) => Mutation($"Replace({Slice.Escape(o)}, {p})", sb => sb.Replace(o, p.Str), (ref ValueStringletBuilder b) => { b.Replace(o, p.Str); return null; })),
        Gen.Select(Inputs.ShortText, Piece, Index, Count).Select((o, p, s, n) => Mutation($"Replace(Stringlet {Slice.Escape(o)}, {p}, {s}, {n})", sb => sb.Replace(o, p.Str, s, n), (ref ValueStringletBuilder b) => { b.Replace((Stringlet)o, p.View, s, n); return null; })),
        Gen.Select(Index, Inputs.Char).Select((i, c) => Mutation($"[{i}] = '{c}'", sb => sb[i] = c, (ref ValueStringletBuilder b) => { b[i] = c; return null; })),
        Gen.Int[-1, 120].Select(n => Mutation($"Length = {n}", sb => sb.Length = n, (ref ValueStringletBuilder b) => { b.Length = n; return null; })),
        Gen.Const(Mutation("Clear()", sb => sb.Clear(), (ref ValueStringletBuilder b) => { b.Clear(); return null; })),
        Gen.Const(Mutation("Append(own text)", sb => sb.Append(sb.ToString()), (ref ValueStringletBuilder b) => { b.Append(b.AsSpan()); return null; })),
        Index.Select(i => Mutation($"Insert({i}, own text)", sb => sb.Insert(i, sb.ToString()), (ref ValueStringletBuilder b) => { b.Insert(i, b.AsSpan()); return null; })),
        Index.Select(i => new ValueBuilderOp($"this[{i}]", sb => sb[i], (ref ValueStringletBuilder b) => b[i])),
        Gen.Select(Index, Count).Select((s, n) => new ValueBuilderOp($"ToString({s}, {n})", sb => sb.ToString(s, n), (ref ValueStringletBuilder b) => b.ToString(s, n))),
        Gen.Select(Needle, Index, Comparison).Select((v, i, c) => new ValueBuilderOp($"IndexOf({Slice.Escape(v)}, {i}, {c})", sb => sb.ToString().IndexOf(v!, i, c), (ref ValueStringletBuilder b) => b.IndexOf(v, i, c))),
        Gen.Select(Needle, Index, Comparison).Select((v, i, c) => new ValueBuilderOp($"LastIndexOf({Slice.Escape(v)}, {i}, {c})", sb => BuilderSearchTests.ModelLastIndexOf(sb.ToString(), v!, i, c), (ref ValueStringletBuilder b) => b.LastIndexOf(v, i, c))),
        Gen.Select(Needle, Comparison).Select((v, c) => new ValueBuilderOp($"StartsWith({Slice.Escape(v)}, {c})", sb => sb.ToString().StartsWith(v!, c), (ref ValueStringletBuilder b) => b.StartsWith(v, c))),
        Gen.Select(Needle, Comparison).Select((v, c) => new ValueBuilderOp($"EndsWith({Slice.Escape(v)}, {c})", sb => sb.ToString().EndsWith(v!, c), (ref ValueStringletBuilder b) => b.EndsWith(v, c))),
        Gen.Select(Needle, Piece, Comparison).Select((o, p, c) => Mutation($"Replace({Slice.Escape(o)}, {p}, {c})",
            sb => { string r = BuilderSearchTests.ModelReplace(sb.ToString(), o!, p.Str, 0, sb.Length, c); sb.Clear().Append(r); },
            (ref ValueStringletBuilder b) => { b.Replace(o, p.View, c); return null; })));

    [Test]
    public async Task ValueStringletBuilderMatchesStringBuilder()
    {
        Any.List[1, 40].Sample(Run, iter: 3000);
        await Task.CompletedTask;
    }

    private static void Run(List<ValueBuilderOp> ops)
    {
        var oracle = new StringBuilder();
        var builder = new ValueStringletBuilder(stackalloc char[8]);
        try
        {
            for (int step = 0; step < ops.Count; step++)
            {
                ValueBuilderOp op = ops[step];
                string expected = Outcome(() => op.Oracle(oracle));
                string actual;
                try
                {
                    object? value = op.Builder(ref builder);
                    actual = Describe(value);
                }
                catch (ArgumentException e)
                {
                    actual = $"{e.GetType().Name}({e.ParamName})";
                }
                catch (Exception e)
                {
                    actual = e.GetType().Name;
                }
                if (!BuilderOps.SameOutcome(expected, actual)) Fail(ops, step, $"outcome: StringBuilder {expected}, ValueStringletBuilder {actual}");
                string text = oracle.ToString();
                if (builder.ToString() != text) Fail(ops, step, $"text: StringBuilder {Slice.Escape(text)}, ValueStringletBuilder {Slice.Escape(builder.ToString())}");
                if (builder.Length != oracle.Length) Fail(ops, step, $"length: {oracle.Length} vs {builder.Length}");
                if (!builder.Equals(text.AsSpan())) Fail(ops, step, "Equals(span) is false");
            }
        }
        finally
        {
            builder.Dispose();
        }
    }

    private static string Outcome(Func<object?> action)
    {
        try
        {
            return Describe(action());
        }
        catch (ArgumentException e)
        {
            return $"{e.GetType().Name}({e.ParamName})";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    private static string Describe(object? value) => value switch
    {
        null => "ok",
        string s => "value " + Slice.Escape(s),
        _ => "value " + Convert.ToString(value, CultureInfo.InvariantCulture),
    };

    private static void Fail(List<ValueBuilderOp> ops, int step, string what) =>
        throw new DiffException($"after step {step} ({ops[step]}): {what}{Environment.NewLine}  sequence: {string.Join(" ; ", ops.Take(step + 1))}");
}
