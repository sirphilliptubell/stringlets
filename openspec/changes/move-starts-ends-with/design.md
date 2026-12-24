# Design

## Context

The layout, the suffixes and the way to prove a move are decided in `restructure-by-member-family` (D3 to D7). This
change only assigns these members to files.

## Goals / Non-Goals

**Goals:** one small folder is enough to work on `StartsWith` or `EndsWith`.

**Non-Goals:** tuning, merging code paths, or moving `Internal/` or the builders' members.

## Decisions

### D1. One file

`Stringlet.StartsEndsWith.cs` holds both members, their `Core` methods and `SameView`. They mirror each other, so a
change to one usually needs the same change in the other, and together they are about 10 KB.

- The .NET Framework paths stay inline as whole statements. Methods of their own would add a call.
- The note on which overloads .NET 11 introduced moves to the file's header comment.

### D2. No log

No attempts are logged for these members, so the folder gets no log and no row in the index until there is one.

## Risks / Trade-offs

- [A move changes compiled code] → `compare-builds` on the package's five targets and the embedded copy's three.
