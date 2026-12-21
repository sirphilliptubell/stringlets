# Proposal

## Why

On the netstandard2.0 build (what .NET Framework apps and netstandard2.0 libraries get), every `OrdinalIgnoreCase`
operation on a partial view, and every `LastIndexOf(string)` overload, copies the view into a temporary string and
calls the runtime's `string` method. Comparing a slice without regard to case (header names, keywords, log levels,
`TrySplitFirst(..., OrdinalIgnoreCase)`) is one of the most common parsing steps, so on .NET Framework these calls
allocate a copy of the text on every call, which is what Stringlet exists to avoid. The copies are there to keep
results identical to the running runtime; for ASCII text, and for ordinal `LastIndexOf`, the result is the same on every
runtime and can be computed in place.

## What Changes

- On the netstandard2.0 build, `OrdinalIgnoreCase` operations compute their result in place when every character
  they need to compare is ASCII, and fall back to the current temporary-string path otherwise:
  - `Equals(Stringlet, StringComparison)` and static `Equals(a, b, StringComparison)`;
  - `Compare(a, b, StringComparison)` and `Compare(a, indexA, b, indexB, length, StringComparison)`;
  - `StartsWith(Stringlet, StringComparison)`, `EndsWith(Stringlet, StringComparison)`;
  - `IndexOf(Stringlet, ..., StringComparison)`, `IndexOf(char, StringComparison)`, `Contains(..., StringComparison)`;
  - `LastIndexOf(Stringlet, ..., StringComparison)`.
- On the netstandard2.0 build, `LastIndexOf(Stringlet, ..., StringComparison)` with `Ordinal` searches the view in
  place when its arguments are in range and the value is not empty, and keeps deferring to the runtime for the
  edge cases where .NET Framework and .NET Core differ.
- Members built on these inherit the change with no code of their own: `StringletComparer.OrdinalIgnoreCase`
  (`Equals`, `Compare`), the split-once and affix helpers (`TrySplitFirst`, `TrySplitLast`, `Before`, `After`,
  `BeforeLast`, `AfterLast`, `RemovePrefix`, `RemoveSuffix` and their `Try` forms) with `OrdinalIgnoreCase`.
- `Replace(old, new, StringComparison.OrdinalIgnoreCase)` on the netstandard2.0 build returns the view without
  allocating when nothing matches, as the spec already requires of no-op producing operations.
- Results do not change on any runtime. net6.0 and later builds are not touched.
- Out of scope: culture-sensitive comparisons (they need the runtime's `CompareInfo`, which has no span API on .NET
  Framework), non-ASCII `OrdinalIgnoreCase` text, and `GetHashCode(StringComparison.OrdinalIgnoreCase)` (which
  must equal the runtime's own hash).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `stringlet-string-api`: adds a requirement that `OrdinalIgnoreCase` search members on ASCII text, ordinal
  `LastIndexOf` with in-range arguments, and no-match `OrdinalIgnoreCase` `Replace` allocate nothing on the
  netstandard2.0 build.
- `stringlet-equality`: adds a requirement that `OrdinalIgnoreCase` `Equals` and `Compare` on ASCII text allocate
  nothing on the netstandard2.0 build.

## Impact

- Code: `src/Stringlet/Stringlet.Search.cs`, `src/Stringlet/Stringlet.Equality.cs`,
  `src/Stringlet/Stringlet.Transform.cs` (netstandard2.0 paths only), and a new internal helper for ASCII
  case-insensitive comparison and search under `src/Stringlet/Internal/`.
- Tests: differential tests in `tests/Stringlet.Tests` with an ASCII-heavy input generator (they run on .NET
  Framework 4.8 and through `Stringlet.Tests.NetStandard`), and allocation guards compiled into
  `Stringlet.Tests.NetStandard`.
- Benchmarks: a comparison against the temporary-string path on .NET Framework 4.8, which needs a `net48` target in
  the benchmark project (the first task of to-do item 13).
- Docs: the netstandard2.0 section of `docs/platform-notes.md`.
- No public API change; no new dependency. `Stringlets.Embedded` picks the change up from the shared source.
