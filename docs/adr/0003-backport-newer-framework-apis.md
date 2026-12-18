# 0003. Newer framework API additions are backported to older targets

- **Status:** Accepted
- **Date:** 2026-12-18

## Context

Stringlet targets `netstandard2.0`, `net6.0`, `net8.0`, `net10.0` and `net11.0`. New .NET versions keep adding members
to `System.String` (for example the .NET 11 `ToUpperOrdinal()` and the `char` + `StringComparison` overloads). If
Stringlet only offered each member on the frameworks that have it, the same code would compile on one target and not
another, and multi-targeting consumers would need `#if` blocks.

## Decision

When we mirror a member that a newer framework added, we also implement it on every older target where that is
possible, with the same behaviour as on the newer framework.

"Possible" means the member's parameter and return types exist on that target. If they don't (for example `Rune`
overloads on `netstandard2.0`), the member is left out there and the README says which targets have it.

## Consequences

- The public API is the same on all targets except where a type is missing, so multi-targeted code needs fewer
  conditionals.
- Older targets sometimes need our own implementation instead of delegating (for example ordinal casing tables),
  and that implementation must still meet [ADR 0002](0002-performance-parity-with-bcl.md) and match the newer
  framework's results, which the tests check differentially.
- The README lists such members and their availability (see ".NET 11 members on every target").
