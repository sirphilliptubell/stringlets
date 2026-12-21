# Proposal

## Why

Taking the text between two markers is one of the most common string jobs (`"[INFO] ..."`, `key="value"`,
`<b>bold</b>`), and today it takes two searches and index arithmetic, or `After(left).Before(right)`, which gives a
surprising answer when `right` is missing. The library already has a `Between`, but it means something else (the gap
between two slices of one source), and keeping both meanings under one name is a trap: a one-argument call with a
string literal compiles, binds to the slice method and throws.

## What Changes

- **New search methods:** `Between(left, right)` returns the view after the first `left` and before the first `right`
  that follows it: `"The quick brown fox jumped".Between("quick ", "ed")` is `"brown fox jump"`. `TryBetween(left,
  right, out result)` reports whether both delimiters were found. When either is missing, `Between` returns the empty
  view at the end of this view, and `TryBetween` returns false with that same view. Overloads: `(char, char)`,
  `(Stringlet, Stringlet)`, `(Stringlet, Stringlet, StringComparison)`; ordinal by default, `Ordinal` and
  `OrdinalIgnoreCase` only, as for `Before`/`After`.
- **New enumerator:** `EnumerateBetween(left, right)` yields every non-overlapping match left to right, as a struct
  enumerable that also implements `IEnumerable<Stringlet>`, like `EnumerateSplit`. Empty delimiters throw.
- **BREAKING (no known users; the package is pre-1.0):** the slice-to-slice `Between(Stringlet other)` and
  `TryBetween(Stringlet other, out Stringlet result)` are renamed `GapTo` and `TryGapTo`. Behavior is unchanged.
- Documentation: the additions table and the "Slices relative to the source" section in `docs/migrating.md`, the
  mention in `docs/text-io.md`, and a short example of the new methods.

## Capabilities

### New Capabilities
- `delimiter-search`: the text between two delimiters in a Stringlet, singly (`Between`, `TryBetween`) and for every
  occurrence (`EnumerateBetween`).

### Modified Capabilities
- `source-navigation`: the gap between two slices is now `GapTo` / `TryGapTo` instead of `Between` / `TryBetween`.

## Impact

- **Code:** `src/Stringlet/Stringlet.Navigation.cs` (rename), `src/Stringlet/Stringlet.SplitOnce.cs` or a new
  `src/Stringlet/Stringlet.Between.cs` (new methods and the enumerable), `Internal/ThrowHelper.cs` (messages naming
  `GapTo`), `PublicAPI.Unshipped.txt` for all five targets. `Stringlets.Embedded` picks them up with the source.
- **Tests:** `tests/Stringlet.Tests/RelativeSliceTests.cs` and `RelativeSliceAllocationTests.cs` (rename), new tests
  and allocation tests for the delimiter methods, on all test targets and the netstandard2.0 build.
- **Docs:** `docs/migrating.md`, `docs/text-io.md` (checked by the documentation snippet tests).
- **Dependencies:** none.
