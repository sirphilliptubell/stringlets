# Tasks

## 1. Implementation

- [x] 1.1 Add `TryBefore`, `TryAfter`, `TryBeforeLast` and `TryAfterLast` (three overloads each) to
  `src/Stringlet/Stringlet.SplitOnce.cs`, delegating to `TrySplitFirst`/`TrySplitLast`. Each group gets XML docs with
  an `<example>`. Verify: builds on all five targets, and the 12 symbols are in the five `PublicAPI.Unshipped.txt`
  files with no RS0016 warnings.

## 2. Tests

- [x] 2.1 Tests for the spec scenarios and arguments, plus a CsCheck property that each `Try` method matches
  `TrySplitFirst`/`TrySplitLast` and the non-`Try` method (same bool; same source, start and length). Verify: passes
  on net48, net10.0 and Stringlet.Tests.NetStandard.
- [x] 2.2 Allocation test (net8.0+). Verify: 0 bytes, including in Stringlet.Tests.NetStandard.

## 3. Documentation and verification

- [x] 3.1 `docs/migrating.md`: add the `Try` forms to the `Before`/`After` row, and a line in the paragraph after it.
  Verify: the doc snippet and XML example tests pass.
- [x] 3.2 Run the full Release suite and `openspec validate add-try-before-after --strict`. Verify: no failures, no
  new warnings.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
