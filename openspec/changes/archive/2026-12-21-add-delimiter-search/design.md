# Design

## Context

- `Before`, `After`, `TrySplitFirst` (`src/Stringlet/Stringlet.SplitOnce.cs`) already find a separator with `IndexOf`
  (ordinal or ordinal-ignore-case), validate it (`ArgumentNullException`, `CheckOrdinalComparison`) and build views
  with `SliceUnchecked`. On netstandard2.0 their ignore-case search is now in place for ASCII text (archived change
  `allocation-free-ignore-case-netstandard`).
- The positional `Between`/`TryBetween` live in `src/Stringlet/Stringlet.Navigation.cs` on one private range core, with
  messages in `Internal/ThrowHelper.cs` that name the methods. They are in `PublicAPI.Unshipped.txt` but were in the
  v0.12.0 tag.
- `EnumerateSplit` (`Stringlet.Split.cs`) is the model for a struct enumerable that is also `IEnumerable<Stringlet>`.

## Goals / Non-Goals

**Goals:**
- One search core for `Between`, `TryBetween` and `EnumerateBetween`, so they cannot disagree.
- The rename is mechanical: no behavior change to the slice-to-slice method.

**Non-Goals:**
- Balanced (nested) delimiters: a parser's job.
- `BetweenLast` (last pair, or outermost pair): can be added later without changing these.
- Culture-aware comparisons: excluded for the same reason as `TrySplitFirst` (match length, netstandard2.0).
- Mixed overloads such as `(char, Stringlet)`: `char` has no implicit conversion to Stringlet, so `Between('[', "]")`
  doesn't compile; callers use two strings. Adding the mixed shapes doubles the overload count for little gain.

## Decisions

### D1. Built on `TrySplitFirst`
`TryBetween(left, right, comparison, out result)` is `TrySplitFirst(left, comparison, out _, out var rest)` then
`rest.TrySplitFirst(right, comparison, out var inner, out _)`. The empty-separator rule (empty matches at the start),
null-state handling and argument validation then come from the split methods, which the spec relies on: an empty
`right` matching "immediately after `left`" is exactly the empty separator matching at the start of the rest.
- Argument names differ (`left`/`right` instead of `separator`), so validate both delimiters up front with their own
  names before delegating; the delegated checks then never fire.
- **Rejected: `After(left).Before(right)`**, which returns the rest of the text when `right` is missing.

### D2. A miss returns the empty view at the end, also from `TryBetween`
`Between` returns the empty view at the end of this view on a miss (user decision), matching what `After` returns on a
miss. `TryBetween` returns the same view rather than the null state, so `Between(x, y)` is always `TryBetween`'s
`result` and the two can share one implementation. The navigation `Try` forms return the null state on failure; the
difference is acceptable because those report invalid arguments, while these report "not found", like
`TrySplitFirst`, whose outputs are never the null state for a non-null source.

### D3. `EnumerateBetween` returns `BetweenEnumerable`
A `readonly struct BetweenEnumerable : IEnumerable<Stringlet>` holding the source view, both delimiters (as Stringlet,
with `char` overloads wrapping a one-character view of a cached string, or a separate char path if wrapping costs a
measurable amount), and the comparison; its `Enumerator` struct keeps the position. Each `MoveNext` runs the D1 search
on the remaining text. Empty delimiters throw at the call (validated in `EnumerateBetween`, not lazily), because an
empty delimiter would match at every position.
- The `char` overloads search with `IndexOf(char)` for speed; a test checks they match the `Stringlet` overloads.

### D4. The rename
`Between(Stringlet other)` → `GapTo(Stringlet other)` and `TryBetween(Stringlet other, out Stringlet result)` →
`TryGapTo`. `ThrowHelper` messages and XML docs change accordingly; the `RangeKind.Between` enum member becomes
`RangeKind.Gap`. No `[Obsolete]` forwarding member: it would keep the one-argument `Between` that this change removes
to avoid the binding trap, and the package has no known users.

## Risks / Trade-offs

- [Someone on v0.12.0 used `a.Between(b)`] → It now fails to compile (no one-argument overload), not silently changes
  behavior; the release notes name the new method.
- [`TryBetween` returning a non-null view on failure surprises users of the navigation `Try` forms] → XML docs state
  it, and the spec's "Not found" scenario pins it.

## Migration Plan

Rename call sites `Between(x)` → `GapTo(x)` and `TryBetween(x, out r)` → `TryGapTo(x, out r)`; mention it in the next
release's notes.
