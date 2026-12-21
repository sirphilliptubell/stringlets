# Tasks

## 1. Search core

- [x] 1.1 Add the internal comparison-aware search helper (design D2) over spans, with the netstandard2.0 ASCII path and
  fallback and .NET 11's empty-value results, and reuse `CheckOrdinalComparison`. Verify: builds on all five targets
  with no warnings.

## 2. StringletBuilder

- [x] 2.1 Add `src/Stringlet/StringletBuilder.Search.cs` with `Contains`, `IndexOf`, `LastIndexOf`, `StartsWith`,
  `EndsWith` (`Stringlet` and `char`, optional comparison and `startIndex`) and `Equals(Stringlet, StringComparison)`,
  searching a pooled copy for multi-segment builders and the segment directly otherwise (D1). Verify: builds on all
  targets.
- [x] 2.2 Generalize `ReplaceCore`/`Rebuild` to a `StringComparison` (D3) and add the two ignore-case `Replace`
  overloads (D4). Verify: the existing builder tests still pass unchanged.
- [x] 2.3 Tests: the spec scenarios on `StringletBuilder`, a differential CsCheck test against the `string` members of
  `ToString()` (on .NET 11 semantics) with values spanning segment boundaries, non-ASCII letters and both comparisons,
  a test that unmatched referenced text stays referenced after an ignore-case `Replace`, and the new operations added
  to the model-based fidelity test. Verify: passes on net48, net8.0, net10.0, net11.0 and in
  Stringlet.Tests.NetStandard.

## 3. ValueStringletBuilder

- [x] 3.1 Add the same members to `ValueStringletBuilder` over `AsSpan()` (returning `void` from `Replace`, like its
  other edits). Verify: builds on all targets.
- [x] 3.2 Tests: the spec scenarios and the differential test on `ValueStringletBuilder`, and the new operations in its
  model-based test. Verify: passes on all test targets and in Stringlet.Tests.NetStandard.

## 4. Allocation, API and documentation

- [x] 4.1 Allocation tests (net8.0+, `Allocations.Measure`) for each search and comparison member on a multi-segment
  `StringletBuilder` and a `ValueStringletBuilder`, both comparisons on ASCII text. Verify: 0 bytes, including in
  Stringlet.Tests.NetStandard.
- [x] 4.2 Add the new members to `PublicAPI.Unshipped.txt` for all five targets; `docs/builders.md`: a section on
  searching and comparing builders (ordinal default, removal with `Replace(value, "")`, ignore-case `Replace`, the copy
  cost for large builders); `docs/migrating.md`: rows in the additions table; `to-do.md` item 23 marked as proposed.
  Verify: no RS0016 warnings, and the documentation snippet tests pass.

## 5. Verification

- [x] 5.1 Run the full Release suite (`dotnet test --solution Stringlet.slnx -c Release`) and
  `openspec validate add-builder-search --strict`. Verify: no failures, no new warnings.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
