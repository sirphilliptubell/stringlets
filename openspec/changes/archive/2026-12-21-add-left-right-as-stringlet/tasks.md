# Tasks

## 1. Left and Right

- [x] 1.1 Add `Left(int count)` and `Right(int count)` to `Stringlet` (design D1, D2), with XML docs stating "at most
  `count` characters" and the contrast with `Slice`; add them to `PublicAPI.Unshipped.txt` for all five targets.
  Verify: builds on all targets with no warnings and no RS0016.
- [x] 1.2 Tests: every `Left`/`Right` scenario of the spec delta, plus a CsCheck property that for random views
  (slices of longer strings, the null state) and counts in [0, Length + 5], the result equals
  `Slice(0, Math.Min(count, Length))` / `Slice(Length - Math.Min(count, Length))` with the same source and start.
  Verify: passes on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.

## 2. AsStringlet

- [x] 2.1 Add `StringletStringExtensions` with `AsStringlet()`, `AsStringlet(int start)` and `AsStringlet(int start,
  int length)` delegating to the constructors (D3); add them to `PublicAPI.Unshipped.txt`. Verify: builds on all
  targets, and `Stringlets.Embedded`'s integration tests show the class generated `internal`.
- [x] 2.2 Tests: the `AsStringlet` scenarios, including null and out-of-range arguments matching the constructors'
  exceptions and parameter names. Verify: passes on all test targets and in Stringlet.Tests.NetStandard.

## 3. Allocation and documentation

- [x] 3.1 Allocation test (net8.0+, `Allocations.Measure`) for `Left`, `Right` and `AsStringlet`. Verify: 0 bytes.
- [x] 3.2 `docs/migrating.md`: rows in the additions table and a compiled example (`text.AsStringlet().Left(2)`,
  `"abc".AsStringlet().Left(100)`) with the clamping note. Verify: the documentation snippet tests pass.

## 4. Verification

- [x] 4.1 Run the full Release suite (`dotnet test --solution Stringlet.slnx -c Release`, including the embedded
  integration tests) and `openspec validate add-left-right-as-stringlet --strict`. Verify: no failures, no new warnings.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
