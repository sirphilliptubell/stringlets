# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns these members to files.

## Goals / Non-Goals

**Goals:** one folder is enough to work on `Concat`, `Join` or `Format`.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, `Create`, padding or normalization.

## Decisions

### D1. Files

| File | Holds |
|---|---|
| `Stringlet.Concat.cs` | `Concat`, `+`, `ConcatSpans`, `ConcatViews` |
| `Stringlet.Concat.Framework.cs` | `ConcatFramework` |
| `Stringlet.Join.cs` | `Join`, `JoinCore`, `JoinObjects`, `JoinEnumerable` |
| `Stringlet.Join.Framework.cs` | `JoinFramework` |
| `Stringlet.Format.cs` | `Format` and its argument helpers |

- `Join` and `Format` share a folder with `Concat` because they were tuned and logged together, and `Join` converts
  objects through `Concat`.
- `Format(IFormatProvider, CompositeFormat, params ReadOnlySpan<object>)` has an `#if` that closes after the member's
  end. It is written out in both branches, which keeps each target's tokens the same.

### D2. The logs

- "Concat of two views on .NET Framework" and "AllocateForFill's span on .NET Framework", which builds on it, go to
  `ATTEMPTS.Framework.md`. So does the paragraph on .NET Framework that ends the second section on `Join`, under the
  same heading.
- The other sections on the three members go to `ATTEMPTS.md`. `building-strings.md` keeps padding and normalization.
- `general.md` points to the attempts on `AllocateForFill`, since other families use it.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the family's names after the move.
