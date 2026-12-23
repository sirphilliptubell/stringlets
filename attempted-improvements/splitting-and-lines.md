# Splitting and lines

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## Split(char[]) at 8 characters (item 3)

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

**Correction (later):** the 8-character text is `"ddnegsni"`, with no separator, so the case is one search and one
piece; the three-pieces idea below is wrong. See "Split(char[]): no-separator check" further down.

**Not yet found:** where the remaining ~10 ns goes. The text has two adjacent separators (", ") and so three pieces,
one of them empty, against two pieces in the `Split(char)` benchmark; per-piece cost (a 16-byte `Stringlet` per
element) may be the difference rather than the search. A next step would be a BenchmarkDotNet micro-benchmark of
`TryBuild` alone with the same input, rather than a `Func`-based probe, whose delegate overhead hid the differences.

## ReplaceLineEndings (item 6)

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

## Split(Regex) (item 10)

**Goal:** 1.77x at 8 characters. The input has no match, so the cost was renting a 16-element pooled array (and
clearing it on return) to hold one piece.

**Kept:** `ToArray` takes the first match before renting anything, and returns the whole view as a one-element array
when there is none, or when `count` is 1. Quick run: 8 characters 0.82x (the committed code read 1.84x in the same
session), 32 and 256 unchanged.

**Tried, not kept:** the pieces' bounds on the stack (`IntBuffer`, 16 pieces before it rents) and an exact-size array
for every input, removing the pooled `Stringlet[]`: 1.35x at 8, 0.89x at 32, 0.91x at 256, against 1.84x / 0.90x /
0.86x for the committed code. The early return does better at 8 and is simpler.

**Measuring note:** on this pair, quick runs read 32 and 256 characters at about 0.9x where the stored full run says
0.71x and 0.62x, for the same code. Comparing a quick run with the stored ratio made both attempts look like
regressions at first; compare against a quick run of the committed code instead (`git stash`, run, `git stash pop`).

## EnumerateSplit and EnumerateLines (items 18, 38, 42)

**Not changed.** Quick run of the committed code in this session:
- EnumerateSplit: 1.25/0.64/0.36x.
- EnumerateSplit(string): 1.12/0.91/0.57x.
- EnumerateLines: 1.16/1.16/1.06x.

At 8 characters each input is one piece without a separator. What remains is the fixed cost of building and copying
the enumerator. `SplitEnumerator` serves every separator kind, so its fields total about 100 bytes. Shrinking it
would mean a separate public enumerator type per mode, which changes the return type of `EnumerateSplit`: an API
decision, the same as noted for EnumerateBetween.

`LineEnumerator` makes the same `IndexOfAny(SearchValues)` call per line as `MemoryExtensions.EnumerateLines`. The
remaining ~15% is slicing a three-field view instead of a two-field span, which has no cheaper form.

## GetLineIndex and GetLinePosition at 32 on .NET 8 (regression from item 1)

**Kept.** Three changes:
- `GetLineIndex` has its own count-only path instead of `GetLinePosition().LineIndex`. On .NET 8 a returned
  `(int, int)` is written as two 4-byte stores and read back as one 8-byte load, which stalls store forwarding. That
  cost ~8 ns even when the view starts at 0. A probe measured 10.5 ns against 1.1 ns.
- The scalar loops read a span, so the bounds check runs once instead of per character.
- Each member has its own threshold for each runtime, from single-step sweeps of scalar against vectorized at a given
  start (scalar below):

  | | .NET 8 | .NET 10 |
  |---|---|---|
  | GetLineIndex (Contains + Count) | 25 | 8 |
  | GetLinePosition (Contains + Count + LastIndexOf) | 41 | 15 |

  Example of the .NET 8 GetLineIndex sweep: at 24, scalar 13.0-13.6 ns against vector 14.6-15.5 ns; at 25, scalar
  13.5-13.9 ns against vector 12.3 ns. On .NET 10, GetLinePosition's vector time jumps from 8 to 12.8 ns at 16;
  from 16 to 19 the two are within 0.5 ns.

Quick run against the committed code:

| | Committed code | Now |
|---|---|---|
| GetLineIndex at 8, .NET 8 | 8.3 ns | 1.2 ns |
| GetLineIndex at 32, .NET 8 | 1.65x | 0.73x |
| GetLineIndex at 32, .NET 10 | 0.89x | 0.53x |
| GetLinePosition at 32, .NET 8 | 1.64x | 1.14x |
| GetLinePosition at 32, .NET 10 | 0.78x | 0.74x |

The 256 cases are unchanged or faster. The property test now also checks `GetLineIndex`.

## EnumerateSplit(char) (.NET 8: 1.88x at 8; .NET 10: 1.49x at 8)

**Kept:** when fewer than `ShortSeparatorScan` characters are left to search, the direct path scans for the
separator with a scalar loop instead of `IndexOf`. Swept one length at a time, scalar against `IndexOf(char)` on text
without the separator: the scalar loop wins below 10 characters on .NET 8 and below 8 on .NET 10. Two rounds against
the committed code: .NET 8 at 32 went to 66.4 ns from 70.8-72.0 ns; 8 and 256, and all of .NET 10, are level. A first
guess of 16 measured about the same, within noise.

**Still open:** .NET 8 at 8 is 45 ns against string's 24 ns for a single piece. The search is ~2 ns of that; the rest
is building and copying the ~100-byte enumerator (see items 18/38).

**Kept, the rest of .NET 8's gap at 8:** the .NET 8 JIT didn't inline `SplitEnumerator`'s nine-argument constructor.
`foreach` built the enumerator in a temporary, copied it (112 bytes) into its own local, and zeroed a 288-byte frame.
`AggressiveInlining` on the constructor and `GetEnumerator` builds it in place. Two rounds: .NET 8 at 8, 30.6-31.7 ns
against 43.8-45.0 ns (1.24-1.26x, was 1.71-1.88x); at 32, 50.7-50.9 ns against 65.8-66.3 ns. .NET 10 is level.

## Split(char[]): no-separator check (.NET 8: 2.38x at 8; .NET 10: 1.61x)

From a perf-ideas agent, which found that the 8-character input (`"ddnegsni"`) holds no separator: the case is "one
search, one piece", and almost all the time went to the splitting machinery around that one search.

**Tried, not kept:** `AggressiveInlining` on the `SplitEnumerable` constructor and `ToArray`, so `Split(char[])`
doesn't build and copy the 72-byte enumerable. Two rounds: .NET 8 at 8 48.6-52.6 ns against 50.2-53.1, .NET 10 within
noise.

**Kept:** below 16 characters (where the array builder's own vectorized pass starts), `Split(char[])` with two or
three separators searches once; when none occurs it returns the view as the only piece, skipping the enumerable and
the array builder. .NET 8 and later. Two rounds against the committed code: .NET 8 at 8 18.1-20.8 ns against 51.9-56.6
(0.85-1.03x string, was 2.4-2.5x); .NET 10 14.1-14.2 against 33.7-34.0 (0.78-0.80x). 32 and 256 level on .NET 8; on
.NET 10, 256 read 399 against 380-384 ns in both rounds.

**Also tried:** checking the length in `Split` itself, so long text goes straight to the old path: .NET 10 at 8 got
worse (17.2-18.1 ns) and 256 was no better (385-400 against 377-387), so the 256 difference reads as noise and the
first version stays.

**Next from the agent's list:** text that does contain separators. Calling the array builder directly from the `char[]`
overloads (measured before only on .NET 10), a 2-3 separator collector without `IndexOfAny` calls, passing scalars
instead of views into `Whole`/`Build` on .NET 8, a short path without `PositionBuffer` and `try/finally`, and a scalar
pass on .NET Framework.

## Split(string): no-separator check (.NET 8: 1.5-1.6x at 8)

The 8-character input is the same `"ddnegsni"`, without ", ", so the same idea as Split(char[]) applies.

**Kept:** below 16 characters, with the default options, `Split(Stringlet)` (which a string argument binds to)
searches once for the separator and returns the view as the only piece when it does not occur. .NET 8 and later. Two
rounds against the committed code at 8: .NET 8 23.8-24.4 ns against 41.1-44.3 (0.87-0.93x string, was 1.5-1.6x);
.NET 10 19.7-19.8 against 33.0-35.2. 32 and 256 level.

## Split(char): no-separator check (.NET 8: 1.2-1.3x at 8)

Same input, `"ddnegsni"` without a space.

**Kept:** below 16 characters, with the default options, `Split(char)` searches once and returns the view as the only
piece when the separator does not occur (.NET 8 and later). Two rounds at 8: .NET 8 11.3-12.2 ns against 25.7-25.9
(0.53-0.58x string, was 1.2x); .NET 10 9.7-10.4 against 19.5 (0.51-0.53x). 32 and 256 level on .NET 8. **.NET 10 at 256
read 226-229 ns against 208-210 in both rounds**, though that path never enters the check; over all four baseline runs
of this session the same case spread 208-223 ns, so this may be layout or noise, but it is unconfirmed. Re-check it in
the full recording.

**Tried, not kept:** the check in a `NoInlining` helper, so the long path's code stays as before: .NET 10 at 256 level
(216-224 against 220-223), but 8 lost part of the gain (.NET 8 14.5-15.6 ns, .NET 10 12.2-14.5) and .NET 8 at 32 read
54.6-55.7 against 46.0-46.8 in both rounds.

## ReadLines(TextReader) with a StringReader (about 3x string at 8 on .NET 8 and .NET 10)

The 8-character input is one line without a terminator, so the case is fixed cost: the sequence object, interface
calls, and the block logic around a `StringReader` that is taken whole anyway.

**Kept:** `ReadLines(TextReader, int)` returns a smaller class for a reader of exactly type `StringReader`: it takes the
text with `ReadToEnd` on the first `MoveNext` (as before, so nothing is read until enumeration) and yields views over it
with the same line logic (`LineBlockBuffer.TakeLine`, now shared), with no block buffer. 56 B allocated instead of 80.
Two rounds against the committed code:
- 8: .NET 8 26.8-31.1 ns against 40.1-42.3; .NET 10 22.0-24.2 against 34.9-37.5; net48 92.9-118.1 against 128.2-129.9.
- 32: .NET 8 82.9-88.2 against 94.4-99.4; .NET 10 71.3-74.2 against 91.0-94.7; net48 201.8-212.7 against 239.9-240.1.
- 256: level on all three.

**Still open:** 8 stays about 2x string (one allocation and the `IEnumerable` interface calls against a plain
`ReadLine` loop over a `StringReader` that returns its own string); .NET Framework 1.5-2.2x at every length.

## ReplaceLineEndings at 32 (.NET 10: 1.19-1.31x)

The 32-character text has four line endings, two of them already `\r\n`; with `Environment.NewLine` ("\r\n") only the
two lone `\n` are replaced.

**Kept:** a replacement of one or two characters (`Environment.NewLine`, "\n", "|"...) is written with direct stores
instead of a `CopyTo` call per line ending. A noisy session (string's own time at 32 on .NET 10 spread 70-80 ns), but
both rounds moved the same way: .NET 10 at 32 82.8 and 93.6 ns against 92.1 and 96.8 (1.13-1.17x string, was
1.25-1.31x), at 256 379 and 415 against 467 and 494; .NET 8 at 32 114.8 and 116.9 against 124.5 and 132.5. 8 unchanged
(no line ending there).

**Still open:** .NET 10 at 32 about 1.15x; .NET 8 at 8 1.3-1.4x (no line ending, so only the first search: 21 ns against
16).

**Kept:** the 128-bit step now also runs after the 256-bit loop, for a tail of 8 to 15 characters (before, it ran only
on hardware without 256-bit vectors, and such a tail went character by character). .NET 8 at 32 105.9 and 106.1 ns
against 117.5 and 129.3. .NET 10 at 32 79.6 and 86.8 against 77.6 and 97.8: level within this session's noise (string's
own time moved 15 ns between rounds). 256 level on both.

**Kept (before .NET 10 only):** both overloads reach the work through a private method that takes the replacement as a
span, so the parameterless one no longer passes `Environment.NewLine` as a view by value. Two rounds: .NET 8 at 8 18.5
and 19.3 ns against 21.3 and 21.2 (1.25-1.29x string, was 1.43x); net48 at 8 60.8 and 60.3 against 69.7 and 70.0, at 32
474.9 and 471.8 against 513.0 and 502.0. 32 and 256 level on .NET 8.

**Tried, not kept on .NET 10:** the same change there doubled 8 (12.3-13.1 ns against 5.9) and slowed 32 (93-109 against
78-83), with or without `AggressiveInlining` on the private method, so .NET 10 keeps the old code.

**Still open:** .NET 8 at 8 about 1.25x (no line ending: one search); .NET Framework 1.6-1.7x at 32 and 256.
