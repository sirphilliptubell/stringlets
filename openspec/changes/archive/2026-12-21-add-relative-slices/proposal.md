# Proposal

## Why

A Stringlet remembers its source string and position, which `Substring` throws away, but the API doesn't use that
yet: getting the text around a slice, or joining two slices back together, takes `OriginalString` and `Start`
arithmetic. Separately, `TrySplitFirst` needs two `out` variables even when only one side is wanted, so it can't be
chained: `b.Before("brown").Trim()` is the natural way to write it.

## What Changes

- **Search methods:** `Before(x)`, `After(x)`, `BeforeLast(x)` and `AfterLast(x)` return the view before or after the
  first or last occurrence of `x`, with `char`, `Stringlet` and `Stringlet` + `StringComparison` overloads. They return
  exactly what `TrySplitFirst` and `TrySplitLast` return as `before` and `after`, so a miss gives the whole view from
  `Before` and an empty view from `After`. Ordinal by default; only `Ordinal` and `OrdinalIgnoreCase` are accepted, as
  for `TrySplitFirst`.
- **Position properties:** `Preceding` and `Following` return the source string's text before and after this view.
- **Range methods:** for two slices of the same source string, `a.Through(b)` (from the start of `a` to the end of
  `b`), `a.Until(b)` (from the start of `a` to the start of `b`) and `a.Between(b)` (from the end of `a` to the start
  of `b`). They throw standard argument exceptions for a different source, the wrong order or a null-state argument.
- **Non-throwing forms:** `TryThrough`, `TryUntil` and `TryBetween` return `false` instead of throwing, because slices
  of one text can come from different strings (lines from `ReadLines`, pooled or detached copies).
- **Source check:** `SharesSourceWith(other)` tells whether two views are over the same string object.
- README: rows in the "Additions beyond `System.String`" table, and a short section on slices relative to the source,
  including the caveat that these members depend on where a Stringlet came from, not only on its text.
- `to-do.md`: an item to evaluate culture-aware comparisons for `TrySplitFirst` and the new search methods together.

No breaking changes.

## Capabilities

### New Capabilities
- `source-navigation`: views relative to a Stringlet's position in its source string (`Preceding`, `Following`), the
  range between two slices of the same source (`Through`, `Until`, `Between` and their `Try` forms) and the
  same-source check.

### Modified Capabilities
- `split-once`: adds `Before`, `After`, `BeforeLast` and `AfterLast`, single-result forms of `TrySplitFirst` and
  `TrySplitLast`.

## Impact

- **Code:** `src/Stringlet/Stringlet.SplitOnce.cs` (search methods) and a new `src/Stringlet/Stringlet.Navigation.cs`;
  `PublicAPI.Unshipped.txt` for all five targets. `Stringlets.Embedded` picks the members up with the source.
- **Tests:** new tests in `tests/Stringlet.Tests`, run on net48, net8.0, net10.0, net11.0 and against the
  netstandard2.0 build; allocation tests on net8.0+.
- **Docs:** `README.md` (checked by `ReadmeSnippetTests`), `to-do.md`.
- **Dependencies:** none.
