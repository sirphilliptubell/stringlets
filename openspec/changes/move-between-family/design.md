# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns the between members to files.

## Goals / Non-Goals

**Goals:** one folder is enough to work on this family.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, `Keep` or the split-once members.

## Decisions

### D1. Files

| File | Holds |
|---|---|
| `Stringlet.Between.cs` | `Between`, `TryBetween`, the core before .NET 10, the delimiter search and its thresholds |
| `Stringlet.Between.Net10.cs` | the .NET 10 core: `TryBetweenFrom` by reference and `FindBetween` |
| `Stringlet.EnumerateBetween.cs` | `EnumerateBetween`, `BetweenEnumerable`, `BetweenEnumerator` |

- The core before .NET 10 serves .NET 8, net6.0 and netstandard2.0. No suffix covers those three, so it stays in the
  main file under `#if !NET10_0_OR_GREATER`.
- `BetweenEnumerator.MoveNext` keeps its .NET 10 statements inline.

### D2. The logs

The paragraph on idea 7 is about .NET Framework only and goes to `ATTEMPTS.Framework.md`, under the heading it had. The
rest goes to `ATTEMPTS.md`. The attempt on idea 7 changed `AsciiIgnoreCase.TryIndexOf`, which `IndexOf` and `Contains`
use too, so the search family's log points to it.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the family's names after the move.
