# Split and EnumerateSplit: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
[How to read the entries](../../../../attempted-improvements/README.md).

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

## Split at several strings (.NET 10: 2.9x string at 8, 2x at 256; .NET 8: 2.5x and 1.8x; no reference benchmark)

**Kept (.NET 8 and later):** `SplitStrings` for `Split(string[], None)`: one pass that tests bit `c % 64` of the separators' first
characters, compares only where it is set, and notes where each separator starts and ends. Before, the enumerator searched the rest
of the text for each separator again at every piece. A probe with fully optimized code, ns, after against before (string), "ab, cd; "
repeated:

| | 8 | 32 | 256 | 2000 |
|---|---|---|---|---|
| .NET 10, two separators | 40 / 178 (61) | 121 / 410 (205) | 765 / 2772 (1402) | 5744 / 19554 (10986) |
| .NET 10, six | 49 / 239 (93) | 150 / 609 (322) | 1055 / 4237 (2392) | 7655 / 31184 (19614) |
| .NET 8, two separators | 43 / 200 (79) | 124 / 441 (239) | 790 / 2844 (1552) | 5910 / 19938 (11959) |
| .NET 10, two, nothing found | 21 / 92 (32) | 55 / 186 (105) | 336 / 1049 (698) | 2451 / 7717 (5401) |

**Still open:** an array of one string isn't sent to `Split(string)`, whose search is vectorized. `Split(Stringlet[])`, a count and
`RemoveEmptyEntries` still go through the enumerator.

## EnumerateSplit: no view stored for each piece (.NET 8: 1.4-1.5x string at 8; .NET 10: 1.2-1.5x)

**Kept (every runtime):** `SplitEnumerator` keeps the current piece as a start and a length over a string that is stored once, at the first
piece, and `Current` makes the view. It stored a view for each piece, and storing the reference in it costs a GC write barrier. Trimming works
on the numbers too, except on .NET 10. `EnumerateLines` and `ReadLines` gained from the same. Two rounds, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET 8 | 24-25 / 30 (22-23) | 47-48 / 49-51 (82-91) | 210-211 / 220-227 (504-540) |
| .NET 8, a string | 36 / 37-38 (24-25) | 102-109 / 111 (154-157) | 549-564 / 575-576 (1027-1064) |
| .NET 10 | 13 / 24-25 (18-21) | 33 / 45 (71-76) | 163-164 / 186-187 (465-510) |
| .NET 10, a string | 20 / 29 (24-26) | 82-85 / 105-106 (117-133) | 496-519 / 565-580 (889-1354) |
| .NET Framework | 61 / 64 (34-36) | 113 / 122-123 (145-151) | 622-626 / 705-706 (1042-1188) |
| .NET Framework, a string | 73 / 70 (33-34) | 134 / 135-161 (200-247) | 692-693 / 732-744 (1280-1354) |

**Costs:** a string separator at 8 characters on .NET Framework 1-3. In a probe with fully optimized code, empty text on .NET 8 33 against 29.

On .NET Framework, splitting at any white-space also reads the string itself instead of a portable span. In that probe: 16 characters 198 against
306, 512 characters of words 1685 against 3236.

**Tried on the way:**
- Special lengths for "no piece" and "the empty piece of a null source" instead of the string stored at the first piece: 8 characters
  faster, but `Current` had to test for them, and 256 characters took 45% longer on .NET 8 and .NET 10.
- `Trim()` of a view for each trimmed piece, as before: 5-17% slower than before on .NET Framework, 17% on .NET 8 at 512 characters. The loops
  of `TrimPiece` on .NET 10: words at 512 characters 1715 against 1441.
