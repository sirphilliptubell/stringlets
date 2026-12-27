# Replace and ReplaceLineEndings: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

## Replace(string, string) with a one-character old value (item 21)

**Kept:** when the old value is one character, all its positions are collected in one vectorized pass
(`SplitArray.CollectChar`, as `Split` does) instead of one `IndexOf` call per match, after a plain `IndexOf` check so
text without a match returns at once. Quick run against the committed code in the same session: 0.73/0.87/0.72x
(was 1.41/1.37/1.24x) at 8/32/256. Without that first check, text with no match went from 8.8 to 21 ns, paying for
the collector's stack buffer and `finally` block. Adds a differential test over long, match-dense text.

## Replace(char, char) (item 30)

**Tried, not kept:** copying with `new string(span)` and then replacing in place in the new string (no `string.Create`
delegate): 1.27/1.67/1.54x against 1.11/1.17/1.19x for the committed code in the same session. The current code
(search, then copy the prefix and `Replace` the rest straight into the result) is already close to string, and in
this session's baseline it was level at 8 and 256 and within 1.2x at 32.

## Replace(string, string, OrdinalIgnoreCase) with a one-character old value (item 25)

**Kept:** on .NET 8+, an ASCII old character in ASCII-only text matches exactly its two ASCII cases. Both are
collected in one vectorized pass (`SplitArray.CollectEitherChar`) and replaced as in item 21. Text with any non-ASCII
character keeps the general ignore-case search, since characters such as U+017F may meet an ASCII letter under
ordinal casing. Quick run against the committed code in the same session: 0.82/0.98/0.83x (was 1.06/1.20/1.29x).
Adds a differential test with ASCII text and with U+017F, U+0131 and U+212A.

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

## Replace(char, char) (.NET 8: 1.70x at 8; .NET 10: 1.37x at 8)

At 8 characters the text holds no space, so both sides search and return the original. **Kept on .NET 10:**
`Replace` only searches; building the result is a method of its own, written in place with `AllocateForFill`
instead of `string.Create` and its state. Two rounds against the committed code: 0.99-1.05 / 1.12-1.19 /
1.12-1.18x (was 1.33-1.39 / 1.13-1.53 / 1.17-1.41x).

**Not kept on .NET 8:**
- The same split brought 8 to 1.06-1.15x (from 1.51-1.61x).
- But it made replacing slower in three alternating rounds: 1.30-1.31x against 1.09-1.14x at 32, and 1.24-1.79x
  against 0.94-1.10x at 256.
- With `AllocateForFill` as well, 32 was 1.46-1.55x.

## Replace(string, string): short new values written directly

**Kept:** `BuildReplacement` writes a new value of one or two characters with direct stores instead of a `CopyTo`
call per match, as Join and ReplaceLineEndings now do. Two rounds against the committed code (benchmark: `" "` to
`", "`):
- .NET 8: 32 71.2-72.8 ns against 82.4-85.9; 256 345.6-355.6 against 489.5-497.8. 8 level.
- .NET 10: 256 325.1-332.9 against 472.7-473.3; 32 63.9 and 91.1 against 74.0-76.6 (one outlier); 8 level.
- .NET Framework: 32 309.9-310.0 against 360.3-365.7; 256 1516-1541 against 2116-2121.
- Ignore-case replacement ("E" to "3") at 256: .NET 8 191-200 against 210-215, .NET 10 about 180 against 224.

## Replace(char, char) on .NET 8, one method written in place

**Tried, not kept:** keeping `Replace` one method (the split was slower before) but building the result with
`AllocateForFill` instead of `string.Create` and its state tuple. Two rounds: 8 7.7 ns against 8.9-10.0 (string
5.9), but 32 34.5-35.6 against 25.2-26.2 and 256 67.0-67.8 against 52.4-60.9. On .NET 8, writing into an
`AllocateForFill` result has now lost to `string.Create` in three members (here, the casing `CaseConverted`, and the
split Replace above); on .NET 10 it wins.

A probe of the allocation alone on .NET 8 (copy 8/32/256 characters into the new string): `string.Create` with state 9.6 / 10.8 / 39.9 ns, the `AllocateForFill` pattern 11.5 / 13.0 / 39.2. That is about 2 ns, not the 9 ns lost at 32, so the rest is elsewhere (code layout or inlining around the call).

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

## Replace(string, string) with a one-character old value in short text (.NET 8: 2x string at 8; .NET 10: 1.6x)

**Kept (.NET 8 and later):** when the text has a match, is at most 12 characters long and the new value at most 2,
`ReplaceCharShort` counts the matches in one loop and writes the result in another, without a buffer for positions. A probe
with fully optimized code, ns, after against before (string):

| | 4 characters | 8 | 12 |
|---|---|---|---|
| .NET 10, one match, to "" | 30 / 64 (34) | 35 / 61 (34) | 48 / 65 (34) |
| .NET 10, words, to two characters | 35 / 63 (34) | 40 / 66 (49) | 50 / 68 (51) |
| .NET 10, half of the text matches, to "" | 28 / 83 (56) | 34 / 103 (87) | 39 / 126 (110) |
| .NET 8, one match, to "" | 33 / 67 (34) | 42 / 65 (36) | 46 / 67 (37) |

No match, longer text and longer new values are level.

**Limits:** with one match in 16 characters it was level, in 20 slower (.NET 10 73 against 63). A new value of ten characters was
slower with many matches (129 against 110 at 8).

**Tried, not kept:** the counting loop in place of the search for text without a match: 17-23 against 14-16 up to 16 characters.

## Replace ignoring case, one ASCII character

**Kept (.NET 8 and later):** the check that the whole text is ASCII is gone. Ignoring case, an ASCII character equals exactly its two ASCII
forms, whatever stands around it (`SearchTests.AsciiEqualsOnlyItsTwoCasesIgnoringCase`), so text with accents no longer takes the general
search. No reference benchmark replaces a single character. A probe, ns, after against before (string):

| | .NET 8 | .NET 10 |
|---|---|---|
| Accented, 32 | 131 / 274 (251) | 118 / 242 (233) |
| Accented, 256 | 510 / 1620 (1562) | 486 / 1448 (1409) |
| ASCII, 32 | 127 / 134 (255) | 117 / 119 (235) |
| Nothing to replace, ASCII, 256 | 37 / 49 (42) | 36 / 45 (40) |

A comma on .NET 10 read up to 4 slower at 16 and 32 and 10 slower at 256, with the same search as before.

## Replace(char, char) in one pass (.NET 8: 1.7x string at 8; .NET 10: 1.2x at 256)

**Kept:** two changes that only pay together on .NET 8.

1. .NET 8: building the result is a method of its own, as on .NET 10, but it takes the string, the start and the length instead of the view,
   and keeps `string.Create`. Alone: 8 5.5-6.0 against 8.8-9.7, but 32 26.7-28.2 against 24.3-25.3.
2. .NET 8 and later: with the first match among the first 65 characters, one vectorized `Replace` over the whole text, instead of a copy up
   to the match and a `Replace` of the rest. A long text before the match is still copied, which is cheaper.

Two rounds, ns, after against before (string):

| | 8 (no match) | 32 | 256 |
|---|---|---|---|
| .NET 8 | 5.8-6.2 / 8.8-9.9 (5.9) | 25.9-26.6 / 24.8-27.1 (23) | 49-50 / 52-57 (48-52) |
| .NET 10 | 3.6-3.8 / 3.7-3.8 (3.8) | 16-17 / 20-21 (17-19) | 46 / 49-52 (42-45) |

A probe with no match, a match at the start, in the middle or at the end, and every fourth character, from 1 to 2000 characters: .NET 8 4 to
12 less up to 100 characters, then level or less; .NET 10 2 to 5 less up to 100, then level.

**Cost:** .NET 10 2 ns more at 7 characters, where `Replace` has no vector to use.

**Still open:** 4 to 7 ns over string when something is replaced: on .NET 8 `string.Create`'s state, on .NET 10 the empty result's setup.

## ReplaceLineEndings in short text (.NET 8: 1.3x string at 8)

**Kept (.NET 8 only):** up to 32 characters, the first line ending is found with the comparisons that `CollectLineEndings` uses
(`IndexOfLineEnding`) instead of `SearchValues`, whose set reaches outside ASCII and is slow to start there. Text without one returns before
anything about the replacement is worked out. Two rounds, ns, after against before (string): 8 8.0-8.4 against 18.7 (14-17), 32 104 against
98-128 (101-108), 256 481-494 against 476-484 (701-1123); the benchmark has line endings at 32 and 256.

A probe of one line ending at the start, at the end or nowhere, from 0 to 32 characters: without one 8-14 against 16-19 (13-18), with one at
the start level, with only one at the end 0 to 7 more (72-80 against 67-74), and with `\r\n` at the end, which stays as it is, up to 5 more
(31 against 25 at 32).

**Tried on the way:**

- Testing for any line ending first and then searching with `SearchValues` as before: without one the same gain, but with one 5-10 more.
- Only the new search, without the early return: 15 at 8, and 2-12 less with a line ending as well.
- **On .NET 10:** the first of these. 8 4.0-4.2 against 5.7-6.4 (5.7-6.1), but in the probe 10 more from 33 characters on, where nothing had
  changed but the size of the method, and 5-15 more with a line ending.

## Replace(string, string) without a match (.NET 8: 1.4x string at 8)

**Tried, not kept:** the public method only searches, and a method of its own builds the result from the first match on, as for
`Replace(char, char)`. Two rounds, ns, after against before (string): .NET 8 level at every length (8 11.8-12.7 against 12.3-12.5, string 9.0-9.6);
.NET 10 8 14 against 5.4 (6), 32 73-76 against 61-65, 256 352-361 against 345-352.

## Replace(char, char): the first match from which the start is copied (`ShortReplacePrefix`)

**Kept:** 256 instead of 64, which had only been compared up to 62. Both ways forced, the first match at 16 to 2000, 10 and 200 characters after it, ns, one
pass / copy first:

| | after it | 64 | 128 | 256 | 512 | 2000 |
|---|---|---|---|---|---|---|
| .NET 8 | 10 | 30 / 33 | 39 / 40 | 55 / 57 | 97 / 97 | 352 / 301 |
| | 200 | 49 / 52 | 59 / 60 | 79 / 82 | 124 / 123 | 403 / 352 |
| .NET 10 | 10 | 22 / 24 | 31 / 36 | 47 / 56 | 90 / 97 | 419 / 324 |
| | 200 | 41 / 43 | 50 / 56 | 70 / 75 | 126 / 121 | 485 / 323 |

The finished build: .NET 8 level, .NET 10 at 128 and 256 50 against 64 and 70 against 87 with 200 after it, 36 against 32 and 51 against 49 with 10.

**Nearby thresholds:** `ShortLine` in `ReplaceLineEndings` was swept in the same session and kept at 32 (`thresholds.md` has the times): without a line
ending the comparisons win up to 96 characters, with one at the end `IndexOfAny` wins at any length.
