# Proposal

## Why

`Before`, `After`, `BeforeLast` and `AfterLast` don't say whether the separator was found: `Before` returns the whole
view and `After` an empty one when it's missing. To branch on that, callers use `TrySplitFirst` with two `out`
variables, one of which they ignore. A `Try` form of each returns the one side they want and whether the separator
was there.

## What Changes

- New `TryBefore`, `TryAfter`, `TryBeforeLast` and `TryAfterLast` on `Stringlet`, each with three overloads:
  - `(char separator, out Stringlet result)`.
  - `(Stringlet separator, out Stringlet result)`, ordinal.
  - `(Stringlet separator, StringComparison comparisonType, out Stringlet result)`.
- They return what `TrySplitFirst` or `TrySplitLast` return, and `result` is always what `Before`, `After`,
  `BeforeLast` or `AfterLast` return. So on a miss they give false, with the whole view for the `Before` forms and the
  empty view at the end for the `After` forms.
- Arguments are validated as the split methods validate them.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `split-once`: adds a requirement for the `Try` forms of the search methods. The existing requirements are
  unchanged.

## Impact

- **Code:** `src/Stringlet/Stringlet.SplitOnce.cs`.
- **Public API:** 12 new overloads in `PublicAPI.Unshipped.txt` for all five targets.
- **Tests and docs:** split-once tests and allocation tests, `<example>`s, and `docs/migrating.md`.
