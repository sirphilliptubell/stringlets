# Tasks

## 1. Line index and position

- [x] 1.1 Add `GetLineIndex()` and `GetLinePosition()` to `src/Stringlet/Stringlet.Navigation.cs` with the scan of
  design D2 and XML docs stating the line-break rule, zero-based results, the O(`Start`) cost and the `ReadLines` and
  copy limits; add them to `PublicAPI.Unshipped.txt` for all five targets. Verify: builds on all targets with no
  warnings and no RS0016.
- [x] 1.2 Tests: every scenario of the spec delta (including `\r\n`, lone `\r`, blank lines, a start between `\r` and
  `\n`, the null state and a `Detach()` copy), plus a CsCheck property comparing both methods with a reference count
  built from `Preceding.ToString()` split by `ReadLine` over random sources of letters, `\r` and `\n`. Verify: passes on
  net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.
- [x] 1.3 Allocation test (net8.0+, `Allocations.Measure`) for both methods on a slice of a multi-line string.
  Verify: 0 bytes, including in Stringlet.Tests.NetStandard.

## 2. Documentation

- [x] 2.1 `docs/migrating.md`: rows in the additions table and a compiled example ("line {line + 1}, column
  {column + 1}") with the cost note; `docs/text-io.md`: one sentence that `ReadLines` lines are numbered within their
  block. Verify: the documentation snippet tests pass.

## 3. Verification

- [x] 3.1 Run the full Release suite (`dotnet test --solution Stringlet.slnx -c Release`) and
  `openspec validate add-line-position --strict`. Verify: no failures, no new warnings.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
