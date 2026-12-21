# Tasks

## 1. Integer parsing

- [x] 1.1 Add `src/Stringlet/Internal/InvariantParser.cs` with `TryParseInteger` per design D4 (decimal and hex,
  `ParseStatus` result, compiled on every target). Verify: builds for every target with no warnings.
- [x] 1.2 Add `src/Stringlet/Stringlet.Parsing.cs` with the 32 integer members per D1–D4: style validation first
  (`ArgumentException`, `style`), BCL span overloads with `NumberFormatInfo.InvariantInfo` on net6.0+, the portable
  parser on netstandard2.0. XML docs state invariant culture, the two styles, that the null state parses as empty, and
  that `out var` needs an explicit type. Verify: builds for every target with no warnings once 3.1's API entries exist.
- [x] 1.3 Add `NumberParsingTests` with an example for every integer scenario in `specs/number-parsing/spec.md`, and the
  CsCheck differential properties of D6 for every integer type and both styles, against the public members and the
  portable parser directly (on net48: against .NET Framework's string overloads, recording known differences).
  Verify: pass on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.

## 2. GUID parsing

- [x] 2.1 Add `TryParseGuid` to `InvariantParser` as a credited port of the runtime's `Guid` parsing (D4), and
  `TryParse(out Guid)` / `ParseGuid()` to `Stringlet.Parsing.cs`. Verify: builds for every target with no warnings.
- [x] 2.2 Add the GUID examples and the format-and-mutation differential property (D6) to `NumberParsingTests`.
  Verify: pass on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.

## 3. Public API, allocation, benchmarks and documentation

- [x] 3.1 Append the 34 members to each target's `PublicAPI.Unshipped.txt`. Verify: no RS0016 or RS0017 warnings in a
  Release build.
- [x] 3.2 Add `ParsingAllocationTests` (compiled for net8.0+, including `STRINGLET_NETSTANDARD`) covering the
  "No allocation" scenarios. Verify: pass on net8.0+ and in Stringlet.Tests.NetStandard.
- [x] 3.3 Add `<InternalsVisibleTo Include="Stringlet.Benchmarks" />` and `ParsingBenchmarks` comparing, for a short
  and a long `int`, a `ulong` in hex and a `Guid`: `int.Parse(s.ToString())`, the BCL span overload, `s.TryParse(...)`
  and the portable parser. Run it on net10.0. Verify: `s.TryParse` is within delegation overhead of the BCL span call,
  the portable parser allocates nothing, and results are recorded in `artifacts/benchmarks-parsing`.
- [x] 3.4 README: add the members to the "Additions beyond `System.String`" table (with the `out var` note); in Interop,
  replace ".NET Framework: pass `s.ToString()`" with `s.TryParse(out int n)` / `s.ParseInt32()` and a short snippet;
  add a netstandard2.0 note (portable parser following modern .NET, any .NET Framework differences found in 1.3/2.2)
  and a small benchmark table from 3.3. Verify: ReadmeSnippetTests pass.
- [x] 3.5 Update item 4 in `to-do.md` with a status line naming this change. Verify: the item reads as done.

## 4. Integration check

- [x] 4.1 Run the full Release test suite (including the embedded and generator tests) and
  `openspec validate add-number-parsing --strict`. Verify: all pass.

## Workflow follow-up

- Commit, archive with spec sync, and push only when the user asks.
