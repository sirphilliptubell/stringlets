# Tasks

## 1. Rename the slice-to-slice method (source-navigation)

- [x] 1.1 Rename `Between(Stringlet other)` to `GapTo` and `TryBetween(Stringlet other, out Stringlet result)` to
  `TryGapTo` in `src/Stringlet/Stringlet.Navigation.cs`, with `RangeKind` and the `Internal/ThrowHelper.cs` messages
  (design D4), and update `PublicAPI.Unshipped.txt` for all five targets. Verify: the library builds on all targets
  with no RS0016/RS0017 warnings.
- [x] 1.2 Update `tests/Stringlet.Tests/RelativeSliceTests.cs` and `RelativeSliceAllocationTests.cs` to the new names,
  and `docs/migrating.md` (additions table, "Slices relative to the source" section) and `docs/text-io.md`. Verify:
  the tests pass on net48, net10.0 and in Stringlet.Tests.NetStandard, and the documentation snippet tests pass.

## 2. Between and TryBetween (delimiter-search)

- [x] 2.1 Add `Between` and `TryBetween` with `(char, char)`, `(Stringlet, Stringlet)` and `(Stringlet, Stringlet,
  StringComparison)` overloads, built on `TrySplitFirst` (D1) with up-front validation of `left`/`right`, returning the
  empty view at the end on a miss (D2), with XML docs stating the miss result, the accepted comparisons and that nested
  delimiters are not balanced. Verify: builds on all five targets with no warnings.
- [x] 2.2 Tests: every scenario of the `delimiter-search` spec for these two methods, plus a CsCheck property that
  `Between`/`TryBetween` match `IndexOf` + `Slice` arithmetic for random sources (slices of longer strings, non-ASCII
  text), delimiters (empty, absent, overlapping) and both comparisons, and that the `char` overloads equal the
  `Stringlet` ones. Verify: passes on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.

## 3. EnumerateBetween (delimiter-search)

- [x] 3.1 Add `BetweenEnumerable` and its enumerator (D3) and the three `EnumerateBetween` overloads, throwing for
  empty delimiters at the call. Verify: builds on all targets with no warnings.
- [x] 3.2 Tests: the enumerator scenarios, the LINQ scenario, the empty-delimiter error, and properties that the first
  element equals `TryBetween`'s result and that the sequence equals repeating the `IndexOf` search. Verify: passes on
  all test targets and in Stringlet.Tests.NetStandard.

## 4. Allocation, API and documentation

- [x] 4.1 Allocation tests (net8.0+, `Allocations.Measure`) for `Between`, `TryBetween` and `foreach` over
  `EnumerateBetween`, ordinal and ignore-case on ASCII text. Verify: all report 0 bytes, including in
  Stringlet.Tests.NetStandard.
- [x] 4.2 Add the new members to `PublicAPI.Unshipped.txt` for all five targets, and `docs/migrating.md`: rows in the
  additions table and a compiled example of `Between`, `TryBetween` and `EnumerateBetween` with the miss and nesting
  notes. Verify: no RS0016 warnings, and the documentation snippet tests pass.

## 5. Verification

- [x] 5.1 Run the full Release suite (`dotnet test --solution Stringlet.slnx -c Release`, including the embedded
  integration tests) and `openspec validate add-delimiter-search --strict`. Verify: no failures, no new warnings.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
