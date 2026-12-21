# Design

## Context

- A Stringlet is `(_value, _start, _length)`. `OriginalString` and `Start` are public, and `SliceUnchecked` /
  `CreateUnchecked` build views without validation.
- `TrySplitFirst` and `TrySplitLast` (`src/Stringlet/Stringlet.SplitOnce.cs`) already find the separator, validate it
  (`ArgumentNullException`, `CheckOrdinalComparison`) and build both views in `SplitAt`. Their design (archived
  `add-split-once-helpers`, D2 and D3) makes them ordinal by default and limits them to `Ordinal` and
  `OrdinalIgnoreCase`, because culture-aware matches can differ in length from the separator and netstandard2.0 can't
  report the match length.
- Exceptions go through `Internal/ThrowHelper`, so throwing members stay small enough to inline.

## Goals / Non-Goals

**Goals:**
- One-result search methods that can never disagree with `TrySplitFirst` / `TrySplitLast`.
- Navigation members that are as cheap as a field read plus a bounds calculation.

**Non-Goals:**
- Culture-aware comparisons (deferred for this family and `TrySplitFirst` together; see `to-do.md`).
- Rune or span separators. A `ReadOnlySpan<char>` overload would make a string argument ambiguous with the
  `Stringlet` overload, the same reason `TrySplitFirst` has none.
- Methods that widen a view by a count (`Expand(left, right)`); `Preceding` and `Following` plus slicing cover it.

## Decisions

### D1. Search methods delegate to the split methods
`Before(x)` is `TrySplitFirst(x, out var before, out _)` returning `before`, and likewise for the other three. Every
edge case (miss, empty separator, null state, argument errors, the .NET Framework `LastIndexOf("")` fix) then comes
from one implementation, and the spec can state "the same views as `TrySplitFirst`" and test it as a property.
- **Rejected: Kotlin's rule** (`substringAfter` returns the whole string on a miss). It would make `After(x)` disagree
  with `TrySplitFirst`'s `after`, so the two families would need separate rules and documentation.
- The calls inline to the same code as the split methods; the unused `out` value costs one struct write.

### D2. `Preceding` and `Following` are properties
They take no arguments, are O(1), never throw and don't allocate, which is what the .NET design guidelines ask of a
property. The type already exposes `Start`, `OriginalString` and `IsWholeString` as properties.
- The null state returns the null state, as `Slice` on the null state does. At an edge they return the empty view at
  that position over the same source, so the result can still be used with the range methods.

### D3. Three range methods and the order rules
`Through` keeps both slices, `Until` keeps the first, `Between` keeps neither; "after `a`, through `b`" is
`a.Following.Through(b)`, so no fourth method is needed. Each states the one ordering it needs (`Through`: `b` ends at
or after `a` starts; `Until`: `b` starts at or after `a` starts; `Between`: `b` starts at or after `a` ends) and
otherwise only computes from positions. A reversed order throws rather than swapping the arguments, because in a parser
it almost always means a bug.
- **Rejected: a `bool inclusive` flag.** Named methods read better at the call site and cover the exclusive-end case
  separately, as Kotlin's `..` and `until` do.

### D4. Standard exceptions, checked in a fixed order
`other` null state → `ArgumentNullException`; different string object (including a null-state `this`) →
`ArgumentException`; out of order → `ArgumentOutOfRangeException`. All use parameter name `other`.
- **Rejected: a custom exception type.** Callers who expect mismatches use the `Try` forms, so nobody needs to catch a
  specific type; with `Stringlets.Embedded`, each embedding assembly would get its own copy of the type, so a `catch`
  in one library wouldn't catch another's; and the library otherwise throws only BCL exceptions.
- Messages name the problem and the fix ("…a slice of a different string… Use TryThrough, or check
  SharesSourceWith first.").

### D5. `Try` forms share one core
A private `TryRange(other, kind, out start, out end)` returns a status (OK, null argument, different source, out of
order). The throwing forms map a failure status to `ThrowHelper`; the `Try` forms map it to `false` with
`result = default`. This keeps the two forms from drifting apart.

### D6. Same source means the same string object
`SharesSourceWith` is `_value is not null && ReferenceEquals(_value, other._value)`. Interned literals share one object
and so count as one source; that is still correct, because the result really is a slice of that object.

### D7. File layout
The search methods go into `Stringlet.SplitOnce.cs`, next to what they delegate to. The navigation members go into a
new `Stringlet.Navigation.cs`, which the embedded package picks up automatically, like the other partial files.

## Risks / Trade-offs

- **[Results depend on provenance, not text]** Two equal Stringlets can give different `Preceding` values. → README
  section and XML docs say so plainly, and list the operations that copy (`Detach`, `StringletPool`,
  `StringletDictionary` with `retainedThreshold`).
- **[Lines from `ReadLines` may not share a source]** → The `Try` forms and `SharesSourceWith` exist for this; the
  `ReadLines` docs get a sentence pointing to them.
- **[Name collisions with future `System.String` members]** `Before`/`After` aren't BCL members today. → Handled like
  any new `String` member if one appears.
- **[`OrdinalIgnoreCase` on netstandard2.0 may allocate]** Inherited from `TrySplitFirst` on a partial view. → Same
  documentation as today; no new cost.
