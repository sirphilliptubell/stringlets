# Design

## Context

- The netstandard2.0 paths live behind `#if !NET6_0_OR_GREATER` in `src/Stringlet/Stringlet.Search.cs`,
  `Stringlet.Equality.cs` and `Stringlet.Transform.cs`. Each calls `ToString()` on the view (and often on the value)
  and then the runtime's `string` method. The file header says why: results must match the running runtime exactly,
  .NET Framework included.
- `OrdinalIgnoreCase` is not the same function on every runtime. .NET Framework uses the operating system's casing
  tables, .NET Core 3.x and .NET 5–7 use ICU or NLS, .NET 8 and later ship their own tables, and invariant-globalization
  mode before .NET 8 folds ASCII only. They differ on characters outside ASCII, including some that fold *to* ASCII
  letters (`ı` U+0131, `ſ` U+017F, the Kelvin sign U+212A). On ASCII they all agree: `a`–`z` fold to `A`–`Z` and
  nothing else changes.
- `LastIndexOf(string)` on .NET Framework validates arguments, fixes up `startIndex == Length` and answers an empty
  value differently from .NET Core (the comments at each fallback say so), which is why every overload defers today.
- The .NET 11 char members (`Stringlet.Net11.cs`) already search ASCII chars in place with `IndexOfAny(lower, upper)`;
  they are specified to behave as .NET 11, not as the running runtime, and are not touched here.
- `Stringlet.Tests` runs on net48 (Windows only) against the netstandard2.0 build, and `Stringlet.Tests.NetStandard`
  runs the same tests on net10.0 against that build. Allocation guards use `GC.GetAllocatedBytesForCurrentThread`,
  which .NET Framework lacks.

## Goals / Non-Goals

**Goals:**
- Never return a different answer than today: every new path either produces the runtime's answer by construction or
  falls back to the existing code.
- No extra cost for non-ASCII input beyond the scan that discovers it.

**Non-Goals:**
- Changing net6.0 and later builds, which already use span APIs.
- Making the fast path as fast as `string`'s own native comparison on .NET Framework (see Risks); it must beat the
  temporary-string path it replaces.
- Folding non-ASCII text in place, even with the library's own .NET 11 tables, because they are not the running
  runtime's tables.

## Decisions

### D1. ASCII is the boundary, checked per call
The fast path runs only where every character it relies on is ASCII; anything else falls back to the existing
`ToString()` path for the whole call. ASCII is the one range on which every runtime agrees, so the result is the
runtime's by construction rather than by testing against each runtime.
- **Rejected: the .NET 11 ordinal casing tables** (`Internal/OrdinalCasing.cs`). Correct on .NET 11, but they would
  change answers on .NET Framework for text like `"ı"` vs `"I"`, breaking the exact-fidelity requirement.
- **Rejected: a per-runtime allow-list of non-ASCII characters** that fold to themselves. Needs knowledge of every
  runtime's tables, including the OS's on .NET Framework.

### D2. Comparisons decide in one pass and bail on the first non-ASCII character
`Equals`, `Compare`, `StartsWith` and `EndsWith` walk the compared positions in order, folding `a`–`z` to upper case.
A difference between two ASCII characters decides the result; a non-ASCII character in either operand, before a
decision, abandons the pass and falls back. This is sound because ASCII characters are never part of a surrogate
pair: if every earlier position was ASCII, every runtime has compared exactly those positions one character at a time
and found them equal.
- Folding is to **upper** case, as every runtime does: `Compare("_", "a")` is positive because `'a'` compares as
  `'A'` (0x41) and `'_'` is 0x5F. Folding to lower case would flip the sign for the six characters between `Z` and `a`.
- `Compare` returns the difference of the folded characters, or of the lengths when one is a prefix of the other. Only
  the sign is specified, as for `string.Compare`.
- `Equals` with different lengths returns false before any scan: case folding never changes length on any runtime,
  which is also how `string.Equals(..., OrdinalIgnoreCase)` starts.
- The substring `Compare(a, indexA, b, indexB, length, OrdinalIgnoreCase)` takes the fast path only when `length > 0`
  and both computed lengths are positive with the indices in range; every other argument combination defers to the
  runtime as today, which covers .NET Framework's validation quirks.

### D3. Searches require the whole searched region to be ASCII
`IndexOf`, `LastIndexOf` and `Contains` first check that the value and the searched region are all ASCII, then
search. A non-ASCII character anywhere in the region could fold to an ASCII letter on some runtime and produce a match
earlier (or later) than the one an ASCII-only search finds, so checking only the matched characters is not enough.
- The ASCII check reads four characters at a time as a `ulong` and tests `0xFF80_FF80_FF80_FF80`, which keeps it
  cheap next to the search.
- **Rejected: search first, then check only the prefix up to the match.** It saves the tail of the check on an early
  hit but needs a second code path for misses and for `LastIndexOf`; the full check is simpler and costs one linear
  pass over text already in cache.
- The search finds candidates for the value's first character with `IndexOfAny(lower, upper)` (or `IndexOf` when it is
  not a letter), which `System.Memory` vectorizes on .NET Framework x64, and compares the rest with the fold. The
  worst case is O(n·m), as in .NET Framework's own ignore-case search.
- An empty value defers to the existing path: its answer (`startIndex`, or the .NET 5 change for `LastIndexOf`) is
  runtime-specific and costs nothing to look up there.

### D4. `LastIndexOf` takes the fast path only for plainly valid arguments
The short overloads compute `(startIndex, count)` exactly as `string` delegates them — `(Length - 1, Length)` and
`(startIndex, startIndex + 1)` — and every overload then takes the fast path only when: the value is non-null and
non-empty, the comparison is `Ordinal` or `OrdinalIgnoreCase` (D3 for the latter), the view is non-empty,
`0 <= startIndex < Length` and `0 < count <= startIndex + 1`. The answer is then the last match lying entirely in
`[startIndex - count + 1, startIndex]` on every runtime. Every other combination passes the *original* arguments to
the runtime, as today, so the fix-ups and validation differences stay the runtime's.
- `Ordinal` searches with `System.Memory`'s span `LastIndexOf` on that region.

### D5. `Replace` with `OrdinalIgnoreCase` checks for a match first
Before the `ToString()` path, the netstandard2.0 `ReplaceCore` asks the D3 search whether `oldValue` occurs. A definite
"no" returns the view; a match, or text outside ASCII, continues to the existing path. That makes the no-op case
allocation-free, which the "Allocation avoidance for producing operations" requirement already asks for.

### D6. One internal helper, netstandard2.0 only
The folding compare, the ASCII check and the two searches go into `src/Stringlet/Internal/AsciiIgnoreCase.cs`, compiled
only when `!NET6_0_OR_GREATER`, so the net6.0+ builds carry no dead code. Each member returns a tri-state (decided
true/false or index, or "fall back") so call sites stay a two-line change next to the existing fallback.
`Stringlets.Embedded` compiles it from the same source.

### D7. Testing
- **Differential:** a new ASCII-heavy input generator — letters around the fold boundaries (`@`, `A`, `Z`, `[`, `_`, the backtick, `a`, `z`, `{`),
  digits, space, 0x7F, plus, rarely, `é`, `ı`, `ſ` and U+212A — drives `Equals`, `Compare` (sign), `StartsWith`,
  `EndsWith`, `IndexOf`, `LastIndexOf` (all overloads, with random and boundary indices), `Contains` and `Replace`
  against `string` on mid-string slices. It runs wherever `Stringlet.Tests` runs, so on net48 and through
  `Stringlet.Tests.NetStandard`; the existing generator, mostly non-ASCII, keeps covering the fallback.
- **Allocation:** guards for each member on ASCII slices, compiled into `Stringlet.Tests.NetStandard` only
  (`STRINGLET_NETSTANDARD`), since .NET Framework cannot measure per-thread allocation. That project runs the same
  netstandard2.0 code.

### D8. Benchmarks on .NET Framework 4.8
Add a `net48` target to `benchmarks/Stringlet.Benchmarks` (the first task of to-do item 13) and an
`IgnoreCaseBenchmarks` class: `Equals`, `Compare`, `StartsWith`, `IndexOf` with `OrdinalIgnoreCase` and `LastIndexOf`
with `Ordinal`, on 8-, 32- and 256-character ASCII slices, against the `string` method on an equivalent string and
against the temporary-string path (`s.ToString()` then the `string` method), which is what the build did before.

## Risks / Trade-offs

- [An ASCII rule that some runtime does not follow] → All runtimes fold ASCII the same way, including Mono and
  invariant mode; the differential tests run on .NET Framework 4.8 and .NET 10, and the fallback keeps every other
  character the runtime's.
- [Slower than `string`'s own method on .NET Framework] → `string` compares in native code there, and spans are slower
  on .NET Framework's JIT, so the fast path may lose to a call on a string that already exists. It replaces a copy
  plus that same call, so it must win against that; the benchmark records both, and `docs/benchmarks.md` states the
  gap under ADR 0002 if there is one.
- [Extra scan for non-ASCII text] → Text that fails the check pays for the scan up to the first non-ASCII character
  and then the old path. Comparisons stop at the first such character; searches scan the region once. Measure the
  worst case (non-ASCII at the end of a 256-char slice) in the benchmark.
- [Arguments near the edges of `LastIndexOf`] → D4 limits the fast path to arguments both runtimes treat the same,
  and the tests sweep indices around the edges, empty values and count 0 on both runtimes.
