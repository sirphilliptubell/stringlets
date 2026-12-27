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

The length can't tell how many matches there are: past the limit, text with a match every 25 characters or less was 4 to 65% slower than on the
pinned path. The next entry changes that, and the limit with it.

## Replacing one character by a string in long text, by how common it is

**Kept (`STRINGLET_UNSAFE`):** past `LongReplaceChar`, `ReplaceCharLong` counts the matches in the 128 characters from the first one on, in
vectors. With more than 3 it takes the pinned path (`ReplaceStringFrom`), otherwise the searches over spans, as before. `Replace(" ", "__")`,
three rounds, 16 random texts in turn, ns, after against before:

| A match about every | 801 | 1200 | 1201 | 2000 | 8000 |
|---|---|---|---|---|---|
| 1 | 6703 / 11297 | 10078 / 16827 | 10156 / 16798 | 16897 / 27426 | 65430 / 109906 |
| 6 | 3485 / 3955 | 5165 / 6030 | 5275 / 6020 | 8984 / 10127 | 36358 / 40852 |
| 25 | 1430 / 1508 | 2089 / 2154 | 2129 / 2256 | 3489 / 3531 | 14141 / 15297 |
| 50 | 827 / 898 | 1341 / 1287 | 1288 / 1292 | 2120 / 2109 | 8817 / 9454 |
| none | 80 / 78 | 101 / 98 | 98 / 96 | 143 / 138 | 425 / 422 |

**Costs:** in seven rounds, a match every 300 characters took up to 8% more (627 against 582 at 1201), and one every 100 up to 11% more at 1100
to 1200 (953 against 859) and 1 to 4% more past that.

**`RareMatches` (3 in `MatchSample` = 128), new.** Both sides forced, pinned / spans:

| A match about every | 20 | 30 | 35 | 40 | 45 | 50 | 60 |
|---|---|---|---|---|---|---|---|
| 1400 characters | 2824 / 3005 | 2132 / 2438 | 1997 / 2070 | 1799 / 1934 | 1809 / 1809 | 1592 / 1704 | 1596 / 1566 |
| 2000 | 4062 / 4279 | 2945 / 3177 | 2727 / 2860 | 2470 / 2590 | 2411 / 2406 | 2230 / 2177 | 2330 / 2075 |

They cross at one in 45, and 3 in 128 is one in about 43. Other cuts were not timed. A sample of 256 with 6 took 40 to 70 ns more than one of 128 when
a match comes every 300 characters. Text that starts with many matches and has few later, or the reverse, is judged by its start.

**`LongReplaceChar`, 800 to 1200, in the same change:** the sample is part of the upper side now, so it was swept again, pinned / long path:

| A match about every | 800 | 900 | 1000 | 1100 | 1200 | 1400 | 2000 |
|---|---|---|---|---|---|---|---|
| 6 | 3431 / 3595 | 3911 / 3993 | 4261 / 4418 | 4680 / 4842 | 5218 / 5307 | 6175 / 6197 | 8810 / 9077 |
| 50 | 823 / 933 | 985 / 1003 | 1083 / 1114 | 1210 / 1201 | 1332 / 1285 | 1568 / 1505 | 2378 / 2096 |
| 75 | 673 / 795 | 785 / 830 | 877 / 941 | 959 / 1075 | 1148 / 1089 | 1256 / 1230 | 2018 / 1659 |
| 100 | 676 / 712 | 752 / 767 | 870 / 789 | 981 / 925 | 1073 / 937 | 1137 / 1037 | 1694 / 1383 |
| 300 | 464 / 556 | 508 / 615 | 594 / 641 | 706 / 721 | 750 / 767 | 763 / 855 | 1174 / 1324 |

A match every 100 characters crosses first, near 950, and every 50 to 75 from 1100 to 1200. Times differ by 5 to 10% between runs, so any value
from 1000 to 1200 would do.

**Other nearby thresholds:** `LongFirstMatch`, `ShortReplaceCopy` and `StackMatches` are inside the pinned path, which didn't change; not
swept again.

**Tried on the way:** the check before the choice of path, after the first match was found: the span path then searched for that match again, and
matches 100 to 300 characters apart took 130 to 190 ns more.

## Replace by culture: the length of a match

.NET Framework finds a match by culture without saying how long it is, and "ss" matches "ß". The fallback once took the length of the
value, which left characters behind or threw. `MatchLength` now finds the length by comparing.

**Kept (all builds for netstandard2.0):** a match that is the value itself, but for the case of ASCII letters other than i, is as long as
the value, and is recognized in one loop. A value with a printable ASCII character is never one that the culture ignores. Replacing a word of
four letters by "_" in the German culture, three rounds on net48, ns, now against the version that took the length of the value:

| | 8 | 32 | 256 |
|---|---|---|---|
| no match | 178 / 172 | 279 / 273 | 1096 / 1122 |
| a match every 10, same case | 217 / 210 | 618 / 571 | 4257 / 3860 |
| a match every 10, other case | 224 / 213 | 641 / 583 | 4500 / 3955 |
| "ss" for each "ß" | 552 / throws | 2300 / throws | 18455 / throws |

**Tried, not kept:** without the loop and the check for ASCII, every call cost 80 more, and a match in another case about 200 more.

The results were compared with `string.Replace` on .NET 10 with DOTNET_SYSTEM_GLOBALIZATION_USENLS=1, which searches with Windows too:
374,033 random cases in 14 cultures, many with ignored characters, U+0000, control characters and Hungarian doubled digraphs. One differs, a
Danish "aa" after U+0000 when the value is U+0000 and an ignored character.

## The limits inside the pinned path of Replace(string, string)

**Kept (`STRINGLET_UNSAFE`):** the three rows were guessed or doubtful. Both ways forced on net48, 16 random texts in turn, ns:

- `LongFirstMatch` 112 instead of 64. No match, `FindPinned` / `IndexOf`: 64 23.6 / 31.1, 96 30.3 / 33.9, 112 33.6 / 33.7, 128 37.0 / 35.3. The finished
  build: 64 24.6 against 38.0, 96 31.0 against 40.5, 112 level.
- `ShortReplaceCopy` 32 instead of 16, for the pieces of the text. Ten pieces, loop / `MemoryCopy`: 20 285 / 306, 28 273 / 331, 40 319 / 346, 48 389 / 390.
  The finished build: 20 275 against 306, 24 286 against 296, 32 level. With 40 it was level there too, so the lower one.
- `ShortNewValueCopy` = 16 is split from it, for the new value, which is copied one character at a time: 12 232 / 244, 16 252 / 246, 20 270 / 259.

**Nearby thresholds:** `LongReplaceChar`, `RareMatches` and `MatchSample` choose this path or another; it got faster only for pieces of 17 to 32 characters,
and they were not swept again for that. `StackMatches` sizes a buffer.
