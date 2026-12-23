# Attempted performance improvements

Performance improvements tried on .NET 10 for members where Stringlet is slower than its BCL counterpart, worst
first. Each was changed, measured with `run --quick --targets net10.0` on its own benchmark pairs, and kept only if the
quick run showed it better. Attempts that did not help are described below with their numbers, so they are not tried
again blindly.

Ratios are Stringlet time / BCL time at the 8 / 32 / 256 character lengths; `+N B` is extra allocation.

## Work list

| # | Member | Before (net10.0) | Outcome |
|---|---|---|---|
| 1 | GetLineIndex | 8: 23.81x | kept: 8: 1.3 ns (was 7.1), level (scalar loop for views starting before char 32) |
| 2 | GetLinePosition | 8: 22.97x | kept: 8: 1.5 ns (was 7.4), level (same change) |
| 3 | Split (AnyOf) | 8: 3.92x +8B | partly: 8: 1.58x (was 3.92x) from the no-separator fix; four more attempts did not help (see attempts) |
| 4 | Split | 8: 3.38x +8B | kept: 8: 0.97x (was 3.38x), no-separator case returns the single piece directly |
| 5 | ReadLines | 8: 2.88x +80B | kept earlier tonight: StringReader read without copying (3.20x at 8, 0.80x at 256) |
| 6 | ReplaceLineEndings | 8: 2.67x, 32: 1.36x, 256: 1.29x | kept: 8: 1.05x (was 2.67x), 256: 0.97x (was 1.29x); 32 still 1.34x (see attempts) |
| 7 | Split (String) | 8: 2.44x +8B | kept: 8: 1.05x (was 2.44x), same change |
| 8 | EnumerateBetween (String) | 8: 1.81x | pending |
| 9 | ReadLinesAsync | 8: 1.81x +24B | kept earlier tonight: hand-written async enumerator + StringReader path (1.81x at 8, 0.68x at 256) |
| 10 | Split (Regex) | 8: 1.77x | pending |
| 11 | ToUpper | 8: 1.75x, 32: 1.58x, 256: 1.48x | pending |
| 12 | ToUpperInvariant | 8: 1.72x, 32: 1.56x, 256: 1.44x | pending |
| 13 | ToLowerInvariant | 8: 1.71x, 32: 1.63x, 256: 1.39x | pending |
| 14 | ToLower | 8: 1.69x, 32: 1.50x, 256: 1.35x | pending |
| 15 | EnumerateBetween (IgnoreCase) | 8: 1.60x | pending |
| 16 | ToLower (NonAscii) | 256: 1.50x | pending |
| 17 | ToLowerOrdinal | 8: 1.50x, 32: 1.35x | pending |
| 18 | EnumerateSplit | 8: 1.49x | pending |
| 19 | ToUpperOrdinal | 8: 1.49x, 32: 1.25x, 256: 1.21x | pending |
| 20 | Join | 8: 1.45x, 32: 1.48x | pending |
| 21 | Replace (String) | 8: 1.43x, 32: 1.41x, 256: 1.24x | pending |
| 22 | Equals (IgnoreCase) | 8: 1.41x | pending |
| 23 | ToUpper (NonAscii) | 8: 1.16x, 32: 1.37x, 256: 1.40x | pending |
| 24 | Format | 8: 1.23x +40B, 32: 1.32x +88B, 256: 1.40x +536B | pending |
| 25 | Replace (IgnoreCase) | 256: 1.34x | pending |
| 26 | EnumerateRunes | 8: 1.34x, 32: 1.15x | pending |
| 27 | EncodeToUtf8 | 8: 1.32x | pending |
| 28 | ToString (Casing) | 8: 1.31x | pending |
| 29 | ToLowerInvariant (NonAscii) | 8: 1.31x, 32: 1.27x, 256: 1.22x | pending |
| 30 | Replace | 32: 1.29x, 256: 1.19x | pending |
| 31 | Normalize | 256: 1.29x | pending |
| 32 | EncodeToUtf8 (NonAscii) | 32: 1.25x | pending |
| 33 | IsNormalized (NonAscii) | 8: 1.10x +40B, 32: 1.25x +88B, 256: 1.20x +536B | pending |
| 34 | Compare (IgnoreCase) | 8: 1.24x | pending |
| 35 | LastIndexOf (String) | 32: 1.24x, 256: 1.14x | pending |
| 36 | PadRight | 8: 1.24x | pending |
| 37 | ToUpperInvariant (NonAscii) | 8: 1.17x, 256: 1.23x | pending |
| 38 | EnumerateSplit (String) | 8: 1.23x | pending |
| 39 | PadLeft | 8: 1.21x | pending |
| 40 | Concat | 8: 1.20x | pending |
| 41 | ToUtf8Bytes | 32: 1.16x | pending |
| 42 | EnumerateLines | 32: 1.15x | pending |
| 43 | ToLowerOrdinal (NonAscii) | 8: 1.14x | pending |
| 44 | Normalize (NonAscii) | 8: 1.12x +40B, 32: 1.07x +88B, 256: 1.13x +536B | pending |

## Attempts

### Split(char[]) at 8 characters (item 3)

**Goal:** `Split(params char[])` with two separators on an 8-character view, 1.58x string (30 ns against 19 ns) after the
no-separator fix. `Split(char)` on the same lengths is level, so the gap is specific to the several-separator path.

**Tried, each measured with a quick run of `Split_AnyOf_*` on net10.0 (8 / 32 / 256 characters):**

1. *Call `SplitArray.TryBuild` directly from `Split(params char[])`*, as `Split(char)` does, instead of building a
   `SplitEnumerable` and calling its `ToArray`: 29.8 ns at 8 (was 30.2). Within noise.
2. *A scalar loop in `CollectAnyChar` when fewer than 16 characters remain* (compare each character with the two or
   three separators instead of one `IndexOfAny` call per piece): 34.2 ns at 8, slower.
3. *A `Vector128` pass in `CollectAnyChar` for 8 to 15 characters*, matching the one `CollectChar` has: 30.0 ns at 8,
   no change. So the per-piece `IndexOfAny` calls are not the cost.
4. *1 and 3 together:* 28.6 ns at 8, 0.91x at 32, 0.63x at 256. About 1.5 ns, within the run-to-run spread, for ~25
   lines of code: not kept.

**Not yet found:** where the remaining ~10 ns goes. The text has two adjacent separators (", ") and so three pieces,
one of them empty, against two pieces in the `Split(char)` benchmark; per-piece cost (a 16-byte `Stringlet` per
element) may be the difference rather than the search. A next step would be a BenchmarkDotNet micro-benchmark of
`TryBuild` alone with the same input, rather than a `Func`-based probe, whose delegate overhead hid the differences.

### ReplaceLineEndings (item 6)

**Goal:** 2.67x at 8, 1.36x at 32, 1.29x at 256 on net10.0. The 8-character input holds no line ending, so that case
is only the "nothing to replace" check.

**Kept:**
- The body that writes the result moved to its own method. The front method searches once and returns this view;
  the writer's `stackalloc` and `finally` block no longer set up a costly frame for text with nothing to replace.
  8 characters: 6.4 ns, level with string (was 15.6 ns).
- One vectorized pass collects the line endings from comparison bitmasks (`\n \f \r`, NEL, and LS/PS through one
  masked compare), instead of a `SearchValues` search call per line ending. 256 characters: 0.97x (was 1.29x).
- What the replacement makes skippable (the replacement as a single character, whether it is CRLF) is worked out once
  per call, not on every line ending.

**Tried, not kept:**
- A smaller stack buffer (8 ints instead of 32), to test whether zeroing it costs much: 14.9 ns against 15.6 at 8, no
  real difference. The library cannot use `[SkipLocalsInit]`, which needs `AllowUnsafeBlocks` (off because
  Stringlets.Embedded compiles this source into its users' projects). That is a decision for the maintainer, and would
  affect every `stackalloc` (58 of them).
- An inlined `ContainsAny(NewLineSearch)` check at the top, before the method split: 13.0 ns at 8 (was 15.6). The
  split above did better, so this was replaced.

**Still open:** 32 characters at 1.34x (94 ns against 70). The text is exactly one 256-bit vector with four line
endings, two of them `\r\n` that are skipped. Not yet measured piece by piece.

