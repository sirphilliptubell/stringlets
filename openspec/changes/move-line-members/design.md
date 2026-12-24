# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns the line members to files.

## Goals / Non-Goals

**Goals:** one small folder is enough to work on any of the three.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, `Split(Regex)` or the other navigation members.

## Decisions

### D1. Three folders

The three share no code, so one folder for all would only make a reader load more.

| File | Holds |
|---|---|
| `EnumerateLines/Stringlet.EnumerateLines.cs` | `EnumerateLines`, `LineEnumerable`, `LineEnumerator` |
| `LinePosition/Stringlet.LinePosition.cs` | `GetLineIndex`, `GetLinePosition`, their thresholds and scalar loops |
| `LinePosition/Stringlet.LinePosition.Framework.cs` | the scalar loops over a pinned string |
| `ReadLines/Stringlet.ReadLines.cs` | `ReadLines` and its sequence types |
| `ReadLines/Stringlet.ReadLinesAsync.cs` | `ReadLinesAsync` and `AsyncLineReader`, from .NET 6 on |

- `ShortLineIndex` and `ShortLinePosition` had two bodies each inside one method. Each body is a complete method now, so
  every target still compiles the same tokens.
- `Stringlet.ReadLinesAsync.cs` holds public members, so it takes no suffix although its whole content is under one `#if`.

### D2. The logs

- Each section goes to its member's `ATTEMPTS.md`. None is about .NET Framework only.
- The attempt on `EnumerateLines` stays in the log of `Split`, with the run it was measured in. The log in its own folder
  only points there.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the families' names after the move.
