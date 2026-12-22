# Proposal

## Why

The first full run of the benchmarks reference (2026-12-22) flagged 54 `Stringlet` members as slower than their
`string` counterpart or allocating more, against [ADR 0002](../../../docs/adr/0002-performance-parity-with-bcl.md).
About 40 of them have an avoidable cause: a per-character table lookup, an extra copy, a setup cost, or a portable span
on .NET Framework where `string` already offers an offset-and-length overload. Fixing them now, while the reference is
new, makes it a page of explained exceptions rather than a list of regressions, and turns CI green again.

## What Changes

- **Ordinal casing** (`ToUpperOrdinal`, `ToLowerOrdinal`, and `ToString(Casing)` through them): an ASCII fast path
  instead of a binary search of the casing table for every character (today 20–90× slower).
- **Building new strings** (`Insert`, `Remove`, `PadLeft`, `PadRight`, `Concat`, `Join`, `Replace`,
  `ReplaceLineEndings`): remove the fixed cost of the shared string-creation helper, and on .NET Framework its extra
  copy; use the vectorized searches `string` uses.
- **Splitting and enumerating** (`Split`, `EnumerateSplit`, `EnumerateBetween`, `EnumerateRunes`, `GetEnumerator`,
  `ReadLines`, `ReadLinesAsync`, `GetLineIndex`, `GetLinePosition`): cut setup cost and the extra allocations.
- **Culture casing on .NET 8 and 10** (`ToUpper`, `ToLower`, `ToUpperInvariant`, `ToLowerInvariant`): remove the fixed
  10–20 ns.
- **.NET Framework (netstandard2.0 build)**: where `string` has an offset-and-length overload, call it on the view's
  string instead of going through a portable span: `IndexOf`, `LastIndexOf`, `Contains`, `StartsWith`, `EndsWith`,
  `Before`, `BeforeLast`, `IndexOfAny`, `LastIndexOfAny`, `CompareOrdinal`, `Equals`, `GetHashCode`, `CopyTo`,
  `ToCharArray`, `Create`, `RemovePrefix`, `RemoveSuffix`, `EnumerateLines`, the UTF-8 members, `IsNullOrWhiteSpace`,
  and an ASCII shortcut for `Normalize`/`IsNormalized`.
- Re-run the affected reference benchmarks, and write explanations in `benchmarks/coverage.json` for what remains
  platform-bound (culture-aware comparison and casing on .NET Framework, normalization of non-ASCII text) or is
  shown to be noise, so `check` passes.

No public API changes; every member keeps its results, exceptions and culture behavior.

Out of scope: the types not yet in the reference (`StringletBuilder`, `StringletDictionary`, `StringletPool` and the
extension classes), net6.0 and net11.0 (not measured), and making flagged members faster than `string` where they are
already within the 10% and 2 ns margins.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None: behavior is unchanged, so `skip_specs` is set. The bar is the benchmarks reference's existing rule (from
`add-benchmarks-reference`): a member slower by more than 10% and 2 ns, or allocating more, needs an explanation.

## Impact

- `src/Stringlet`: `Internal/OrdinalCasing.cs`, `Internal/StringFactory.cs`, `Internal/CasingCore.cs`,
  `Stringlet.Transform.cs`, `Stringlet.Statics.cs`, `Stringlet.Split.cs`, `Stringlet.Search.cs`, `Stringlet.cs`,
  the line-reading and UTF-8 files, mostly behind `#if` for the netstandard2.0 build.
- Tests: the existing suites cover behavior; new tests compare the fast paths with the general ones on random input.
- `benchmarks/results/*.json`, `benchmarks/coverage.json`, `docs/benchmarks-reference.md` after the re-run.
- Released as a minor version: no API change, but a visible performance change.
