# Tasks

## 1. Split once

- [x] 1.1 Add `src/Stringlet/Stringlet.SplitOnce.cs` with the six `TrySplitFirst`/`TrySplitLast` overloads per design
  D1, D2 and D4: ordinal by default, `Ordinal`/`OrdinalIgnoreCase` only for the `StringComparison` overloads (D3),
  `ArgumentNullException` (`separator`) for a null-state separator, the empty separator handled before searching, and
  `after` the empty view at the end when not found. XML docs say "ordinal" first and describe the not-found outputs.
  Verify: builds for every target with no warnings.
- [x] 1.2 Add `SplitOnceTests` with an example for every scenario in `specs/split-once/spec.md`, and CsCheck properties
  comparing every overload with `IndexOf`/`LastIndexOf` plus `Slice` (random slices of random strings, non-empty
  separators drawn partly from the text, an alphabet with ASCII and non-ASCII letters such as `é`, `É`, `ß`, `İ`, and
  surrogate pairs). Verify: pass on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.
- [x] 1.3 Add allocation tests for a found and a not-found split of a slice, with each overload kind. Verify: pass on
  net8.0 and later targets.

## 2. Affix removal

- [x] 2.1 Add `RemovePrefix`, `RemoveSuffix`, `TryRemovePrefix` and `TryRemoveSuffix` (`char`, `Stringlet`, and
  `Stringlet` + `StringComparison` each) to the same file, per D2–D4: one occurrence removed, the view unchanged when
  absent, null-state affix throwing `ArgumentNullException`, and the null state matched as empty. Verify: builds for
  every target with no warnings.
- [x] 2.2 Add `AffixRemovalTests` with an example for every scenario in `specs/affix-removal/spec.md`, CsCheck
  properties against `StartsWith`/`EndsWith` (with `StringComparison.Ordinal` or `OrdinalIgnoreCase`) plus `Slice`
  over the same alphabet, including empty affixes, and allocation tests. Verify: pass on every test target and in
  Stringlet.Tests.NetStandard; the allocation tests on net8.0 and later.

## 3. Public API and documentation

- [x] 3.1 Append the new members to each target's `PublicAPI.Unshipped.txt`. Verify: no RS0016 or RS0017 warnings in a
  Release build, and the surface, embedded and generator tests still pass.
- [x] 3.2 Add the members to the README's "Additions beyond `System.String`" table (stating that they are ordinal by
  default), and rewrite the Quick start's request-line parsing and query loop with `TrySplitFirst`/`TrySplitLast`
  while keeping its points (views into the same string, `Start` 16 for the order ID, `ToString()` the only copy).
  Verify: ReadmeSnippetTests pass and the Quick start's printed values are unchanged.

## 4. Integration check

- [x] 4.1 Run the full Release test suite and `openspec validate add-split-once-helpers --strict`. Verify: all pass.

## Workflow follow-up

- Commit, archive with spec sync, and push only when the user asks.
