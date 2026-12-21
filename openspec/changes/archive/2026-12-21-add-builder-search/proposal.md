# Proposal

## Why

Neither builder can look at its own text: `StringBuilder` has no `Contains`, `IndexOf`, `StartsWith` or `EndsWith`,
only ordinal `Equals`, and no way to match ignoring case. Code that checks what it has built so far ("does the header
already contain `charset=`?") or removes a token whatever its case has to call `ToString()` first, which for a
`StringletBuilder` builds the very string the builder exists to avoid. This replaces the earlier request for
`Remove(string)`: removing text is `Replace(value, "")`, and the real gap is searching and ignoring case.

## What Changes

On `StringletBuilder` and `ValueStringletBuilder`:
- `Contains(value)`, `IndexOf(value)`, `LastIndexOf(value)`, `StartsWith(value)` and `EndsWith(value)`, each with
  `Stringlet` and `char` forms, an optional `StringComparison`, and for the index methods an optional `startIndex`.
- `Equals(Stringlet value, StringComparison comparisonType)`.
- `Replace(oldValue, newValue, StringComparison comparisonType)` and `Replace(oldValue, newValue, startIndex, count,
  comparisonType)`. Removing ignoring case is `b.Replace("x-debug", "", StringComparison.OrdinalIgnoreCase)`.
- Ordinal when no comparison is given; only `Ordinal` and `OrdinalIgnoreCase` are accepted, as for `TrySplitFirst`.
- None of them builds the builder's string. Results equal the same call on the builder's text as a `string`.
- Documentation: `docs/builders.md` and the additions table in `docs/migrating.md`. The to-do request for
  `Remove(string)` is dropped in favor of these.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `stringlet-builder`: adds searching, comparing and ignore-case replacing to both builders, beyond the mirrored
  `StringBuilder` surface.

## Impact

- **Code:** `src/Stringlet/StringletBuilder.Edit.cs` (Replace core generalized to a comparison), a new
  `src/Stringlet/StringletBuilder.Search.cs`, `src/Stringlet/ValueStringletBuilder.cs`; uses
  `Internal/AsciiIgnoreCase.cs` on netstandard2.0. `PublicAPI.Unshipped.txt` for all five targets.
- **Tests:** differential tests against `ToString()` with matches across segment boundaries, the builders' model-based
  fidelity test extended with the new operations, allocation tests.
- **Docs:** `docs/builders.md`, `docs/migrating.md`.
- **Dependencies:** none.
