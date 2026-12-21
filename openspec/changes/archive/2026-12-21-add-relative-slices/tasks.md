# Tasks

## 1. Search methods (split-once)

- [x] 1.1 Add `Before`, `After`, `BeforeLast` and `AfterLast` (`char`, `Stringlet`, `Stringlet` + `StringComparison`) to
  `src/Stringlet/Stringlet.SplitOnce.cs`, delegating to `TrySplitFirst` / `TrySplitLast` (design D1), with XML docs that
  state the miss behavior and the accepted comparisons. Verify: the library builds on all five targets with no warnings.
- [x] 1.2 Tests in `tests/Stringlet.Tests`: the spec's scenarios (chained search, last occurrence, miss, ignore case,
  argument errors) and a CsCheck property that each method returns the same source, start and length as the matching
  `TrySplitFirst` / `TrySplitLast` output for random sources, separators (including empty and absent), both comparisons
  and slices of longer strings. Verify: passes on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.

## 2. Navigation members (source-navigation)

- [x] 2.1 Add `src/Stringlet/Stringlet.Navigation.cs` with the `Preceding` and `Following` properties (design D2) and
  `SharesSourceWith` (D6). Verify: builds on all five targets.
- [x] 2.2 Add `Through`, `Until`, `Between` and `TryThrough`, `TryUntil`, `TryBetween` over one private range core
  (D3, D5), with the exceptions and messages of D4 added to `Internal/ThrowHelper.cs`. Verify: builds with no warnings.
- [x] 2.3 Tests: every scenario in `specs/source-navigation/spec.md`, including edges, whole string, null state,
  `Detach()` copies, equal text in different string objects, each exception type with parameter name `other`, and a
  CsCheck property that, for random pairs of slices of one string, each `Try` form returns true exactly when the
  throwing form doesn't throw, and both give the same view, which matches `Substring` arithmetic on the source.
  Verify: passes on all test targets and in Stringlet.Tests.NetStandard.
- [x] 2.4 Allocation tests (net8.0+, `Allocations.Measure`) for the search methods with both comparisons and for every
  navigation member. Verify: all report 0 bytes.

## 3. Public API and documentation

- [x] 3.1 Add the new members to `PublicAPI.Unshipped.txt` for all five targets. Verify: no RS0016 / RS0017 in a
  Release build.
- [x] 3.2 README: rows in "Additions beyond `System.String`", and a section on slices relative to the source with
  compiled examples (`Before`/`After`, `Preceding`/`Following`, `Through`/`Until`/`Between`, `TryThrough` with
  `SharesSourceWith`) and the provenance caveat; a sentence in "Reading lines" that lines may come from different
  block strings. Verify: `ReadmeSnippetTests` pass.
- [x] 3.3 `to-do.md`: add an item to evaluate culture-aware comparisons for `TrySplitFirst` and the new search methods
  together. Verify: the item is present.

## 4. Verification

- [x] 4.1 Run the full Release test suite (all test projects, including analyzer and embedded integration tests) and
  `openspec validate add-relative-slices --strict`. Verify: no failures, and the change is valid.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
