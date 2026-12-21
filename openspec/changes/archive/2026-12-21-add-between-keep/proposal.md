# Proposal

## Why

`Between(left, right)` returns only the text inside the delimiters. Callers who want a delimiter too, such as a whole
`(...)` group or a `key=` prefix with its value, have to widen the view by hand with `Through`, `Until` or index
arithmetic. A flag that says which delimiters to keep makes that one call.

## What Changes

- New `[Flags] public enum Keep : byte` in namespace `Stringlets`: `None = 0`, `Left = 1`, `Right = 2`,
  `Both = Left | Right`.
- New overloads that take a `Keep` after the delimiters (and after the comparison, where there is one):
  - `Between(left, right, keep)`.
  - `TryBetween(left, right, keep, out result)`.
  - `EnumerateBetween(left, right, keep)`.
  - Each for the `(char, char)`, `(Stringlet, Stringlet)` and `(Stringlet, Stringlet, StringComparison)` forms.
- The existing overloads stay and behave as `Keep.None`. Callers get the "optional parameter, default `None`" call
  shape without breaking binary compatibility with 0.13.
- Example: `"za bz".AsStringlet().Between("a", "b", Keep.Left)` returns `"a "`.
- A kept delimiter is the source's text, so with `OrdinalIgnoreCase` it keeps the source's casing.
- A missing delimiter still gives the empty view at the end, whatever `Keep` says.
- An undefined `Keep` value throws `ArgumentOutOfRangeException` with parameter name `keep`.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `delimiter-search`: adds requirements for keeping delimiters in `Between`, `TryBetween` and `EnumerateBetween`.
  The existing requirements are unchanged.

## Impact

- **Code:** `src/Stringlet/Stringlet.Between.cs` (the overloads; the shared search returns the delimiter bounds) and
  a new `src/Stringlet/Keep.cs`.
- **Public API:** new type `Keep` and 9 new overloads, in `PublicAPI.Unshipped.txt` for all five targets.
- **Tests and docs:** delimiter-search tests and allocation tests, `<example>`s (required by the examples coverage
  test), `docs/migrating.md`, and `GeneratorTests`' list of public types.
