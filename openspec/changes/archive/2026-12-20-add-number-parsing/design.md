# Design

## Context

- Since `Stringlet` converts implicitly to `ReadOnlySpan<char>`, `int.Parse(s)` already works on net6.0+ through the
  BCL span overload (guarded by `Stringlet.CompileTests`). On netstandard2.0 there is no span overload to call.
- The BCL's integer parsing (verified on .NET 10, see the spec's scenarios) has edge cases a naive parser gets wrong:
  white space is exactly `\t \n \v \f \r` and space (not U+00A0); trailing `\0` characters are ignored; a format error
  beats overflow (`"99999999999x"` is a `FormatException`); `"-0"` parses as an unsigned 0; hex is two's complement and
  takes leading zeros.
- `Guid.Parse(ReadOnlySpan<char>)` has its own quirks: in the `D` format the first group may start with `+` or `0x`
  (`"+9a646d3-…"` parses as `09a646d3-…`), and the `X` format allows white space between its parts.
- Test projects: `Stringlet.Tests` runs on net48 (netstandard2.0 build on .NET Framework), net8.0, net10.0 and net11.0;
  `Stringlet.Tests.NetStandard` runs the same tests against the netstandard2.0 build on .NET 10 (`STRINGLET_NETSTANDARD`
  defined). `AllocationTests` is compiled only for net8.0+ and not for `STRINGLET_NETSTANDARD`.
- `InternalsVisibleTo` already covers both test projects, not the benchmarks.

## Goals / Non-Goals

**Goals:**
- One parsing call that compiles, behaves identically and doesn't allocate on every target.
- On netstandard2.0, results identical to modern .NET's for every input, not just the common ones.

**Non-Goals:**
- Matching .NET Framework's own parsing where it differs from modern .NET (the netstandard2.0 build follows modern
  .NET; differences found by the net48 tests are documented, not reproduced).
- Exception message text identical to the BCL's (type and `ParamName` match; wording is ours).

## Decisions

### D1. Member shape

Instance overloads chosen by the result type, as decided with the user:

```csharp
public bool TryParse(out int result);                       // NumberStyles.Integer
public bool TryParse(NumberStyles style, out int result);   // Integer or HexNumber
public int ParseInt32();
public int ParseInt32(NumberStyles style);
// same for byte (ParseByte), sbyte (ParseSByte), short (ParseInt16), ushort (ParseUInt16),
// uint (ParseUInt32), long (ParseInt64), ulong (ParseUInt64)
public bool TryParse(out Guid result);
public Guid ParseGuid();
```

34 members, in a new `Stringlet.Parsing.cs`. The style comes before the `out` argument, in the BCL's order
(`int.TryParse(s, style, provider, out result)`). Throwing members are named after the BCL type (`ParseInt32`, not
`ParseInt`), as `Convert.ToInt32` and `BinaryPrimitives` do.

Consequence: `s.TryParse(out var n)` does not compile (nine overloads differ only by the `out` type); callers write the
type. The XML docs and README say so.

Alternatives (offered to the user): a static `StringletParser` class (keeps `Stringlet`'s surface a mirror of
`System.String`, longer calls) and typed names `TryParseInt32(out int)` (works with `out var`, more verbose).

### D2. Style validation is ours and comes first

Both `TryParse` and `Parse*` check `style is NumberStyles.Integer or NumberStyles.HexNumber` and throw
`ArgumentException(paramName: "style")` otherwise, before delegating. This makes the narrower contract identical on
every target (the BCL would accept, for example, `NumberStyles.Number` on net6.0+ but the portable parser doesn't
implement it). Widening later is non-breaking.

### D3. net6.0+: delegate to the BCL

`int.TryParse(AsSpan(), style, NumberFormatInfo.InvariantInfo, out result)` and the matching calls for each type and
`Guid.TryParse(AsSpan(), out result)`. `Parse*` call the BCL's `Parse` span overloads so that the exception types come
from the BCL itself. This is ADR 0002's "fixed delegation overhead".

Amendment (found during implementation): `Guid.TryParse` itself allocates a copy of X-format text that has white space
inside (128 bytes for a typical one, measured on .NET 10), which would break the spec's "No allocation" requirement. So
on net6.0+ the `Guid` members send X-format input (first non-white character `{`, no `-`) to the portable parser, which
gives identical results (checked against .NET 8, 10 and 11 by the differential tests) using a stack or pooled buffer;
everything else delegates.

### D4. netstandard2.0: a portable parser, structured like the runtime's

An internal `Internal/InvariantParser.cs` with:
- `ParseStatus TryParseInteger(ReadOnlySpan<char>, bool hex, ulong maxMagnitude, bool signed, out ulong bits)` returning
  `Ok`, `Format` or `Overflow`, shared by all eight types (each type passes its range and narrows the result).
  - Decimal: skip leading white space; optional `+`/`-`; at least one ASCII digit; keep consuming digits after overflow
    (so a later bad character is still a format error); trailing white space; then only `\0` characters may remain.
    Overflow is reported only after the whole input is well-formed, and `-0` is accepted for unsigned types.
  - Hex: white space, hex digits with leading zeros skipped, then the same trailing rules; more significant digits than
    the type's width is overflow; the bits are the two's-complement value (`"FF"` is `sbyte` -1).
- `bool TryParseGuid(ReadOnlySpan<char>, out Guid)`: a port of the runtime's `Guid` parsing (trim, dispatch on the first
  character and length to `D`/`N`/`B`/`P`/`X`, the same hex-group reader with its `+`/`0x` quirk, the `X` format's
  white-space handling). The runtime is MIT-licensed, like this project; the file header credits it.

Porting the runtime's structure, rather than writing a fresh parser, is what makes "same result for every input"
realistic: the quirks above come from that structure. The differential tests are the check.

`Parse*` on netstandard2.0 map `Format` to `FormatException` and `Overflow` to `OverflowException`.

### D5. Portable parser compiled on every target

The parser is compiled for all targets (only the netstandard2.0 members call it), so:
- the differential tests on net8.0/net10.0/net11.0 can compare it with the BCL directly, in addition to
  `Stringlet.Tests.NetStandard` exercising it through the public members;
- `ParsingBenchmarks` (net10.0) can measure it next to the BCL. This adds
  `<InternalsVisibleTo Include="Stringlet.Benchmarks" />`.

The cost is a few KB of unused IL in the net6.0+ builds and in net6.0+ embedded consumers. Alternative: compile it only
for netstandard2.0 and benchmark through a second benchmark project referencing that build; rejected as more machinery
for the same result.

### D6. Tests

- Examples: one per spec scenario.
- Differential properties (CsCheck), comparing the public members and, directly, the portable parser with the BCL:
  inputs drawn from `0-9`, `a-f`, `A-F`, `+`, `-`, white space, `\0`, `x`, `_`, `٣`, U+00A0 and letters, lengths 0–25,
  as slices at random offsets; every integer type; both styles. GUIDs: random GUIDs formatted with `D`/`N`/`B`/`P`/`X`,
  then mutated (character replaced, removed, inserted, white space inserted, case flipped, `+`/`0x` inserted).
- On net48 the comparison is with .NET Framework's string overloads. Where .NET Framework differs from modern .NET, the
  test asserts the modern result and keeps the input in a list of known differences, which the README reports.
- Allocation tests in a new class compiled for net8.0+ including `STRINGLET_NETSTANDARD`, so the netstandard2.0 build is
  measured too (on .NET 10).

## Risks / Trade-offs

- [Missing a runtime quirk on netstandard2.0] → Porting the runtime's structure (D4) plus mutation-based differential
  tests (D6) on two builds.
- [.NET Framework users see different results from `int.Parse(string)` in edge cases] → Follows modern .NET by design;
  the net48 tests find the differences and the README lists them.
- [`out var` doesn't work with `TryParse`] → Documented; the throwing `Parse<Type>()` members and explicit types
  remain readable.
- [A future static `Stringlet.TryParse(string, IFormatProvider, out Stringlet)` for `IParsable` (to-do item 6)] → Static
  and instance methods may share a name with different parameter lists, so these instance members don't block it.
- [Portable parser slower than the BCL on modern runtimes] → It only runs on netstandard2.0, where the alternative is
  `ToString()` plus parsing. `ParsingBenchmarks` records it next to the BCL's span parsing and `int.Parse(s.ToString())`
  for the README.
