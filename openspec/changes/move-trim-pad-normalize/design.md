# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns these members to files.

## Goals / Non-Goals

**Goals:** one small folder is enough to work on any of the three.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, `Substring` or the copying members.

## Decisions

### D1. Three folders

The three share no code and no attempts, so one folder for all would only make a reader load more.

| File | Holds |
|---|---|
| `Trim/Stringlet.Trim.cs` | `Trim`, `TrimStart`, `TrimEnd` and their shared code |
| `Pad/Stringlet.Pad.cs` | `PadLeft`, `PadRight` |
| `Normalize/Stringlet.Normalize.cs` | `Normalize`, `IsNormalized`, `IsAsciiView` |
| `Normalize/Stringlet.Normalize.Framework.cs` | `IsAsciiFramework` |

- The .NET Framework paths of `Trim` stay inline as whole statements. Methods of their own would add a call.

### D2. The logs

- "IsNormalized and Normalize on .NET Framework" goes to `Normalize/ATTEMPTS.Framework.md`, the other section on them to
  `Normalize/ATTEMPTS.md`, and both sections on padding to `Pad/ATTEMPTS.md`.
- `Trim` has no logged attempts, so it gets no log and no row in the index until there is one.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the families' names after the move.
