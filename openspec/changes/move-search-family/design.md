# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns the search members to files.

## Goals / Non-Goals

**Goals:** one folder is enough to work on search.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, `StartsWith`/`EndsWith`, `Between` or comparison.

## Decisions

### D1. One main file per direction

| File | Holds |
|---|---|
| `Stringlet.IndexOf.cs` | `Contains`, `IndexOf`, `IndexOfAny` for text, `char` and `Rune`; the helpers both directions share |
| `Stringlet.IndexOf.Framework.cs` | `IndexOfSpan`, `IndexOfAnySpan` |
| `Stringlet.LastIndexOf.cs` | `LastIndexOf`, `LastIndexOfAny` for text, `char` and `Rune` |
| `Stringlet.LastIndexOf.Framework.cs` | `LastIndexOfSpan`, `LastIndexOfAnySpan`, `TryLastIndexOfInPlace` |

- `Contains` goes with `IndexOf`, which it calls.
- `StartsWith` and `EndsWith` stay in `Stringlet.Search.cs` until they get a family of their own.
- Statements that differ by runtime stay inline, and each moved member keeps the condition it was under.

### D2. The log

The sections on `LastIndexOf` and on `IndexOf`/`Contains` move word for word. Neither is about .NET Framework only, so
there is no `ATTEMPTS.Framework.md` yet. `search-and-compare.md` keeps the sections on delimiters and comparison.

### D3. Expression bodies that differ by runtime

Six overloads had an `#if` that opened after `=>` and closed after the `;`, which the layout rules don't allow. Each is
written out in full in both branches, under one doc comment. A block body with a `return` in each branch compiles to the
same code, but its tokens differ, so `affected` would list 19 pairs to measure again for nothing.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the family's names after the move.
