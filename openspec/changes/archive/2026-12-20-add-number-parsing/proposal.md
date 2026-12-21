# Proposal

## Why

Parsing a number out of a view is one of the most common things done with one, and on net6.0 and later it is free:
`int.Parse(s)` binds to the BCL's `ReadOnlySpan<char>` overload. On netstandard2.0 and .NET Framework those overloads
don't exist, so code has to call `int.Parse(s.ToString())`, allocating a string per number and undoing the point of the
view. The people most affected are `Stringlet.Embedded` users, who are netstandard2.0 library authors by definition. The
same parsing call should compile and stay allocation-free on every target (ADR 0003).

## What Changes

- **New instance `TryParse` overloads on `Stringlet`**, one per result type, for `byte`, `sbyte`, `short`, `ushort`,
  `int`, `uint`, `long`, `ulong` and `Guid`: `bool TryParse(out int result)`. The integer ones also take a
  `NumberStyles`: `bool TryParse(NumberStyles style, out int result)`.
- **New throwing methods** named after the result type: `ParseByte()`, `ParseSByte()`, `ParseInt16()`, `ParseUInt16()`,
  `ParseInt32()`, `ParseUInt32()`, `ParseInt64()`, `ParseUInt64()` (each also with a `NumberStyles` overload) and
  `ParseGuid()`. They throw `FormatException` or `OverflowException` as the BCL does.
- **Invariant culture, two styles:** `NumberStyles.Integer` (the default: optional surrounding white space and a leading
  `+` or `-`) and `NumberStyles.HexNumber` (optional surrounding white space and hex digits, no sign or prefix). Any
  other style throws `ArgumentException`. `Guid` accepts the formats `Guid.Parse` accepts.
- **Same results as the BCL:** on net6.0+ the members delegate to the BCL span overloads. On netstandard2.0 a portable
  parser produces the same results as modern .NET's (differential tests against the BCL on .NET 10 and .NET Framework;
  any .NET Framework difference is documented).
- **No allocation** on any target, success or failure (`Parse` failures allocate only the exception).
- The null state parses like an empty view: `TryParse` returns false, `Parse*` throws `FormatException`.
- **README:** the members in the "Additions beyond `System.String`" table, Interop's ".NET Framework: pass
  `s.ToString()`" advice replaced, and a netstandard2.0 note.

Out of scope:
- Floating-point and `decimal` parsing: exact round-tripping is hard to get right, and the BCL span overloads cover
  net6.0+.
- Culture-specific parsing (`IFormatProvider`) and other `NumberStyles` flags (thousands separators, parentheses,
  currency). Recorded in `to-do.md` for later evaluation.
- `IParsable<Stringlet>` / static `TryParse(string, out Stringlet)` (to-do item 6); the instance members here don't
  preclude it.

## Capabilities

### New Capabilities

- `number-parsing`: parsing integers and GUIDs from a Stringlet with invariant culture, with the same results as the
  BCL and without allocating, on every target.

### Modified Capabilities

None.

## Impact

- `src/Stringlet`: a new partial file with the public members, and an internal portable parser (used by the
  netstandard2.0 build; compiled on all targets so tests and benchmarks can compare it with the BCL directly).
- `PublicAPI.Unshipped.txt` for all five targets (34 members).
- Tests: examples, differential property tests and allocation tests in `tests/Stringlet.Tests` (also run against the
  netstandard2.0 build by `Stringlet.Tests.NetStandard`, and against .NET Framework by the net48 run).
- Benchmarks: a new `ParsingBenchmarks` class; `InternalsVisibleTo` for the benchmark project.
- README: Additions table, Interop, netstandard2.0 notes.
- Non-breaking. `out var` can't be used with the `TryParse` overloads (the type must be written); documented.
