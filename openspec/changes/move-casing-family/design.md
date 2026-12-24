# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns casing's members to files.

## Goals / Non-Goals

**Goals:** one folder is enough to work on casing, and one runtime's files are enough to tune it there.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`, normalization or the other members of
`Stringlet.Net11.cs`.

## Decisions

### D1. Two main files

Culture and invariant casing share `ChangeCase` and the Latin-1 tables; ordinal casing has its own rules and paths. So
the family has two main files, as `Replace` does.

| File | Holds |
|---|---|
| `Stringlet.Casing.cs` | public members, `ShortInvariantCasing`, `ChangeCase`, `FillCased`, `LatinInvariantCasing` |
| `Stringlet.Casing.Framework.cs` | `CaseAsciiFramework`, `CaseLatinInvariantFramework`, `CaseLatinFramework` |
| `Stringlet.Casing.Net8.cs` | `ChangeCaseInvariantShort`, `CaseLatin1Invariant` |
| `Stringlet.Casing.Net8Plus.cs` | `CaseConverted`; `CaseBits`, `AsciiLanes`, `LaneHighBits` |
| `Stringlet.OrdinalCasing.cs` | public members, `ShortOrdinalCasing`, `ChangeCaseOrdinal` |
| `Stringlet.OrdinalCasing.Framework.cs` | `ChangeCaseOrdinalFramework` |
| `Stringlet.OrdinalCasing.Net10.cs` | `ChangeCaseOrdinalShort` |

- `LatinInvariantCasing` is compiled for .NET 8 and for .NET Framework, which no suffix covers, so it stays in the main
  file under the condition it has.
- The lane helpers are used by .NET 8's invariant path and .NET 10's ordinal path, so they go in `Net8Plus`.
- `IsAsciiFramework` sits among the casing helpers but serves `IsAsciiView`: it stays with normalization.
- Each moved member keeps the condition it was under.

### D2. The log

The three sections about .NET Framework only go to `ATTEMPTS.Framework.md`, all others to `ATTEMPTS.md`, word for word.
Nothing is left in `casing.md`, so it is removed.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked, as `Replace(Rune, Rune)` was in the pilot] → Search every partial file of `Stringlet`
  for the family's names after the move.
