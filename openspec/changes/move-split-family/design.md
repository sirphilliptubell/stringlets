# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns the split members to files.

## Goals / Non-Goals

**Goals:** one folder is enough to work on splitting.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, `Split(Regex)` (it stays with the other regex members)
or `TrySplitFirst`/`TrySplitLast` (they are the base of `Before` and `After`).

## Decisions

### D1. Files

| File | Holds |
|---|---|
| `Stringlet.Split.cs` | `Split`, the no-separator thresholds, `EnumerateToArray` |
| `Stringlet.Split.Net8Plus.cs` | `SplitString` |
| `Stringlet.EnumerateSplit.cs` | `EnumerateSplit`, `SplitMode`, `SplitEnumerable`, `SplitEnumerator` |

- `SplitEnumerator` stays in one piece, with its .NET 8 fields and statements inline: the order of a struct's fields is
  part of its compiled code, and its search reads as one method.

### D2. The log

The section on `EnumerateSplit` and `EnumerateLines` reports one run of both, so it moves whole, and
`splitting-and-lines.md` points to it. The other sections on `Split` and `EnumerateSplit` move with it. The ones on
`Split(Regex)` and lines stay. None is about .NET Framework only.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the family's names after the move.
