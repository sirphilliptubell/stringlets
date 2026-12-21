# Tasks

## 1. Implementation

- [x] 1.1 Add `src/Stringlet/Keep.cs` (`[Flags] public enum Keep : byte`, XML docs with an `<example>`), and add it to
  `GeneratorTests`' list of public types. Verify: builds on all five targets.
- [x] 1.2 Return the delimiter bounds from both `TryBetweenFrom` searches, and add the `Keep` overloads of `Between`,
  `TryBetween` and `EnumerateBetween` (D1, D3, D4), with the enumerator carrying the `Keep`. Each overload group gets an
  `<example>`. Verify: no RS0016 warnings after adding the symbols to the five `PublicAPI.Unshipped.txt` files.

## 2. Tests

- [x] 2.1 Tests for the spec scenarios, plus a CsCheck property: for random text, delimiters, comparison and `Keep`,
  the result equals the `Keep.None` result widened by the matched delimiters (computed with `IndexOf`). Verify: passes
  on net48, net10.0 and Stringlet.Tests.NetStandard. Then break the widening for one flag, confirm a failure, and
  restore it.
- [x] 2.2 Allocation test for the `Keep` overloads (net8.0+). Verify: 0 bytes, including in
  Stringlet.Tests.NetStandard.

## 3. Documentation and verification

- [x] 3.1 `docs/migrating.md`: mention `Keep` in the Between row and the paragraph after it, with one compiled example.
  Verify: the doc snippet and XML example tests pass.
- [x] 3.2 Run the full Release suite and `openspec validate add-between-keep --strict`. Verify: no failures, no new
  warnings.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
