# 0002. Every member is as fast as or faster than its Microsoft counterpart

- **Status:** Accepted
- **Date:** 2026-12-18

## Context

The point of Stringlet is to let people swap `string` for something cheaper. If a mirrored member is noticeably
slower than the `string` (or span) method it replaces, the swap stops being an easy win and users have to profile
each call site.

## Decision

Each Stringlet member must be as fast as or faster than the Microsoft counterpart it mirrors, such as the matching
`System.String` method or `MemoryExtensions` span method.

"As fast as" allows the small, fixed overhead of delegating to the Microsoft implementation (building a span from the
view and calling the BCL). Anything beyond that is a bug: if a member is measurably slower, it is investigated and
fixed, or the gap and its cause are documented.

Allocation counts are held to the same standard: a member never allocates more than its counterpart.

## Consequences

- Performance-sensitive members (for example `Split`, `EnumerateSplit`, trimming and hashing) are compared against
  `string` with BenchmarkDotNet in `benchmarks/Stringlet.Benchmarks` before and after changes.
- Where we can, we delegate to the BCL's vectorized span implementations instead of writing our own loops.
- We accept extra implementation complexity (for example the single-pass `Split` that collects separator positions
  first) when it is needed to meet this bar.
