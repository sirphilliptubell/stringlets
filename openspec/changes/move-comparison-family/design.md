# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns the comparison members to files.

## Goals / Non-Goals

**Goals:** one folder is enough to work on equality or ordering, and one runtime's files are enough to tune it there.

**Non-Goals:** tuning, merging code paths, or moving `Internal/`.

## Decisions

### D1. Files

| File | Holds |
|---|---|
| `Stringlet.Equality.cs` | `Equals`, `==`, `!=`, `GetHashCode`; `EqualsCore` for .NET 6 and later |
| `Stringlet.Equality.Framework.cs` | `SequenceEqualSpan`, `EqualsCore` for netstandard2.0, `TryEqualsAsciiIgnoreCaseFramework` |
| `Stringlet.Comparison.cs` | `Compare`, `CompareTo`, `CompareOrdinal`, `ShortCompareLimit`, `InRange`, `CheckStringComparison` |
| `Stringlet.Comparison.Net10.cs` | `CompareOrdinalShort` |

- `GetHashCode` goes with `Equals`: the two must agree.
- `Stringlet.Equality.Framework.cs` is under `!NET6_0_OR_GREATER`. `TryEqualsAsciiIgnoreCaseFramework` keeps its narrower
  condition inside it.

### D2. `EqualsCore` becomes two methods

It has two signatures, by value and by reference, over one body, which the layout rules don't allow. Each runtime group
gets a complete method, holding exactly the statements it compiled before. Only the `Ordinal` case is written twice.

### D3. The logs

The section on `Equals` on .NET Framework goes to `ATTEMPTS.Framework.md`, except its paragraph on passing the views by
reference, which also says why .NET 8 and .NET 10 don't: that one goes to `ATTEMPTS.md` under the same heading. The
other two sections go to `ATTEMPTS.md`. `search-and-compare.md` keeps the sections on delimiters.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
- [A family member is overlooked] → Search every partial file of `Stringlet` for the family's names after the move.
