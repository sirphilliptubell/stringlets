# Proposal

## Why

The most common parsing step, splitting `key=value`, `host:port` or `name.ext` at one separator, takes an `IndexOf`,
a not-found check and two `Substring` calls with index arithmetic. The README Quick start does it three times. Likewise,
"if it starts with this prefix, take the rest" takes a `StartsWith` and a `Substring` that repeats the prefix length.
Both patterns are easy to get wrong by one, and `string` has nothing better, so Stringlet can make migrated code read
better than the original.

## What Changes

- **New `TrySplitFirst` and `TrySplitLast`** instance methods on `Stringlet`, with `char` and `Stringlet` separators,
  and a `StringComparison` overload for the `Stringlet` separator:
  `bool TrySplitFirst(char separator, out Stringlet before, out Stringlet after)`.
  - Found: `before` and `after` are the views on each side of the first (or last) occurrence, without the separator.
  - Not found: returns false, `before` is this view and `after` is empty, so callers can use `before` either way (as
    Go's `strings.Cut` does).
  - The null state never matches; both outputs are the null state.
- **New `RemovePrefix` and `RemoveSuffix`** returning the view without the prefix or suffix when it is there, and the
  view unchanged otherwise. **New `TryRemovePrefix` and `TryRemoveSuffix`** report whether it was there and return
  the rest through an `out` parameter. Each takes a `Stringlet` (a `string` converts implicitly) or a `char`, and the
  `Stringlet` forms have a `StringComparison` overload.
- **Ordinal by default.** The `StringComparison` overloads accept only `Ordinal` and `OrdinalIgnoreCase`; anything else
  throws `ArgumentException`. (Culture-sensitive matches can have a different length from the separator, which
  older targets can't report; see design D3.)
- All zero-allocation, on every target.
- **README:** the members in the "Additions beyond `System.String`" table, and the Quick start rewritten with them.

Out of scope:
- Splitting at any of several separators, or at a separator found by a `Regex`.
- `Remove` repeated prefixes (that is `TrimStart(char)` for single characters).
- Equivalents on the builders.
- An analyzer suggesting the new members.

## Capabilities

### New Capabilities
- `split-once`: splitting a Stringlet into the views before and after the first or last occurrence of a separator.
- `affix-removal`: removing a single prefix or suffix from a Stringlet when it is present.

### Modified Capabilities
- None. The mirrored `System.String` surface (`stringlet-string-api`) is unchanged; these are additions beyond it.

## Impact

- **New code:** `src/Stringlet/Stringlet.SplitOnce.cs` with all the new instance members.
- **Public API:** new entries in each target's `PublicAPI.Unshipped.txt`; no new types.
- **Surface test:** unaffected; it only checks that every `System.String` member is mirrored.
- **Tests:** an example for every spec scenario, and CsCheck properties against `IndexOf`/`LastIndexOf` plus `Slice`,
  and `StartsWith`/`EndsWith` with the same comparison. Allocation tests.
- **README:** Quick start and additions table.
- **No new dependencies.** Not breaking.
