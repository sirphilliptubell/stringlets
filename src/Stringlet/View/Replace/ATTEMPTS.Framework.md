# Replace and ReplaceLineEndings: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Replace(string, string): short new values written directly

**Kept (.NET Framework, `STRINGLET_UNSAFE`):** `StringFactory.Copy` copies one checked span into another with
`Buffer.MemoryCopy` on .NET Framework (a plain `CopyTo` elsewhere, inlined), and `BuildReplacement` uses it for the
text between matches and for longer new values. Two rounds on net48: 32 265.8-267.6 ns against 312.7-314.2; 256
1096-1115 against 1522-1527 (string 1086-1107: now level); 8 level.

## Replace(char, char) (2.7x string at 8, 2.9x at 32, 2.4x at 256)

**Kept (`STRINGLET_UNSAFE`):** once `IndexOf` has found a match, `ReplacePinned` builds the result from the pinned string,
four characters at a time with bit arithmetic and no branch per character, instead of indexing two portable spans. Two
rounds on net48, ns: 8 9.1-9.2 against 18.9-19.5 (string 7.0); 32 35-36 against 157-158 (54-58); 256 170-194 against
712-719 (314-348).

A probe with other text gained everywhere too: at 256, a match at every other character 155 against 515, one per 60
characters 170 against 439. Text without a match, which never reaches the new code, also got faster (8 12 against 22,
256 39 against 51); the 8-character benchmark is such a text.

**Tried, not kept:** finding the first match in the pinned string too, below 64 characters: text without a match got 2-5 ns
slower at most lengths (8 24 against 19 in the benchmark).

## ReplaceLineEndings (1.3x string at 8, 1.6x at 32, 1.5x at 256)

**Kept (`STRINGLET_UNSAFE`):** two passes over the pinned string with `NewLineSearch` (see
[EnumerateLines](../EnumerateLines/ATTEMPTS.Framework.md)): the first finds the length of the result, the second copies the text
four characters at a time up to each line ending. No position buffer, no spans. Two rounds on net48, ns, after against before
(string, two `Replace` calls): 8 30-37 against 60-61 (54-56); 32 135-137 against 474-477 (281-286); 256 1009-1015 against 3237-3240
(2046-2070).

A probe with `"\n"` and `"\r\n"` gained on every kind of text, 1.4-4 times at 256. Compared with string, one `Replace("\r\n", "\n")`
is still faster on text of short lines (256 characters of words 896 against 1306), but it knows only that one ending.

**Tried, not kept:** checking groups with a non-ASCII character one by one: 2000 characters of Chinese 7054 against 6381 before
the change (now 4596).

## Replace(string, string) (1.3x string at 8, 2.1x at 32)

**Kept (`STRINGLET_UNSAFE`):** `ReplaceStringFramework` finds the matches with `FindPinned`, keeps the first 16 positions on the
stack and any more in a pooled array, and writes the result from the pinned strings, copying pieces of up to 16 characters in a
loop. Two rounds on net48, replacing " " by ", ", ns, after against before (string): 8 (no match) 26-27 against 36-37 (28); 32
132-139 against 261-264 (127-136); 256 786-789 against 1086-1130 (1073-1200).

A probe with random text gained at nearly every length: ", " by "; " in 256 characters of words 1125 against 1900 (string 1135),
with a match every 200 characters or so 222 against 363 (611), without a match 79 against 104 (237).

**Tried, not kept:**

- Searching again for the matches after the 16th while writing: 2000 characters of words 10402 against 9354 for one character.
- `FindPinned` for the first match of one character: 256 characters without a match 92 against 53, since it reads 128 before
  `IndexOf` takes over. From 64 characters `IndexOf` runs at once.
- The new path for one character at every length: with matches about 100 characters apart, 2000 characters 1554 against 1205. Above
  512 characters it keeps the old path, which collects the positions with vectors.
- The stack buffer in the same method as the first search: 33 against 15 for empty text.

## Replace with OrdinalIgnoreCase, ASCII text

**Kept (`STRINGLET_UNSAFE`):** the matches come from the pinned ignore-case search and the result is written once with
`PinnedCopy`. Before, any match copied all three texts to strings for a loop over `CompareInfo.IndexOf`. Text outside ASCII still
goes there. Two rounds on net48, ns, after against before (the counterpart): 8 142-149 against 451-465 (720-743), 32 190-194
against 599-600 (1194-1228), 256 622-642 against 2923-3028 (5536-5693). In a probe, a match at every second character 215 against
775 at 8 and 22951 against 118463 at 2000; no match 60 against 90 at 8; accented text level.

**Tried, not kept:**

- One method for both searches, told apart by a flag: `Replace("o", "xyz")`, ordinal, on 2000 characters 9673 against 8336.
- The two searches with a writer of their own in common: the same case 105 against 90 at 8 and 9335 against 8615 at 2000. So the
  ordinal method is as it was, and the one ignoring case has its own copy of the collecting loop.
- Asking the span search again after the pinned one gave up on text outside ASCII: 316 against 270 at 8.

## The limit between the two ways to replace one character by a string (`LongReplaceChar`)

**Kept:** 800 instead of 512. Both forced at every length, 16 random texts in turn, `Replace(" ", "__")`, ns, `ReplaceStringFrom` / `ReplaceCharSpans`:

| A match about every | 512 | 800 | 1000 | 2000 | 4000 |
|---|---|---|---|---|---|
| 1 | 4319 / 7090 | | | 16634 / 27167 | 32790 / 53877 |
| 6 | 2156 / 2408 | | | 8736 / 9823 | 17884 / 19887 |
| 25 | 857 / 935 | | | 3199 / 3342 | 6252 / 7131 |
| 50 | 532 / 649 | 806 / 854 | 1045 / 1022 | 2058 / 2008 | 4137 / 3979 |
| 100 | 382 / 439 | 569 / 582 | 716 / 684 | 1515 / 1267 | 3021 / 2492 |
| 300 | 233 / 332 | 364 / 434 | 452 / 488 | 893 / 839 | 1804 / 1491 |
| none | 57 / 60 | | | 137 / 144 | 230 / 236 |

Matches 75 to 150 characters apart cross first, from 800 to 900. The old value came from timing 256, 500 and 2000.

**Nearby thresholds:** none changed. `LongFirstMatch`, `ShortReplaceCopy` and `StackMatches` work inside the pinned path, which is the same, and
were not re-swept.

**Still open:** the length can't tell how many matches there are. Past the limit, text with a match every 25 characters or less is 4 to 65% slower
than it would be on the pinned path; the first matches found could decide instead.
