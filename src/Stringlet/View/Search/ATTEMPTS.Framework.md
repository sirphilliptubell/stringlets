# Search: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## IndexOf and LastIndexOf by culture, and ignoring case outside ASCII (2.2x string at 8, extra bytes)

**Kept (all builds for netstandard2.0, no unsafe code):** string's own search with a start and a count, over the view's string,
instead of copying the view first (`IndexOfInRange`, `LastIndexOfInRange`). A probe, ns, after against before (string), on part of
a string: `IndexOf` by culture 8 128 against 170 (117), 256 822 against 1060 (811); `LastIndexOf` 8 137 against 155 (129), 256 906
against 1140 (904). On whole strings, which weren't copied before either, `IndexOf` is up to 13 ns faster and `LastIndexOf` up to
5 ns slower. A value that is part of a string is still copied.

`LastIndexOf` with `Ordinal` or `OrdinalIgnoreCase` pays about 1 ns for its span search being out of line, which the searches
by culture need: with the spans in the same method they were 13 ns slower.

## IndexOf and Contains ignoring case

**Kept (`STRINGLET_UNSAFE`):** `TryIndexOfAsciiIgnoreCaseFramework` checks for ASCII and searches in one pass over the pinned
string, four characters at a time, and stops at the match. Above 128 positions it tries 16, then uses vectorized searches and
checks what they skipped. Two rounds on net48 with the entry above, ns, after against before (string): 8 35 against 93 (115); 32
44-45 against 108-109 (230-232); 256 94 against 159-160 (1092-1109). With an accent in the text: 8 86 against 126 (55); 32 128-131
against 190 (101-106); 256 554-563 against 633-661 (581-593).

**Tried, not kept:** the pass over 64 positions before the vectorized searches at every length: 256 characters 166 against 144
before the change.

What remains with an accent is that the ASCII search starts in vain and string checks its arguments again. 1000 characters with
an accent every 16: 1462 against 1421 on a whole string, 1471 against 1546 on part of one.

## IndexOf(char), IndexOfAny and their Last forms: ranges, and the number of characters

**Kept (all builds for netstandard2.0):**

- The overloads with a range search the range as a view, through the members without one, which use string's own search for short
  text. They searched a portable span. A probe, ns, after against before (string): `IndexOf(char, int, int)` 0 4 against 16 (3),
  8 10 against 18 (6), 32 17 against 22 (12), then level; `LastIndexOf` 5 against 23, 11 against 24, 19 against 29.
- `IndexOfAny` for more than three characters always uses string's search: the span search has vectorized methods for up to three
  only. Five characters: 8 25 against 47 with a range (22), 32 48-51 against 80 (45), 2000 1943 against 2747 (1940). Twenty, span
  against string: 115/57 at 8, 10961/1981 at 2000.
- `LastIndexOfAny` uses the span search from 9 characters on for one to three characters (16 before), and from 32 on for four or
  five; string's for more.

**Costs:** ranges of 16 and more in `IndexOfAny` and `LastIndexOfAny` for up to three characters 2-4 ns, `IndexOf(char, int, int)`
at 36-39 characters 3-6 ns. `IndexOfAny` at 8 16.9 against 16.1-16.4 (string 13.2).

## LastIndexOf ignoring case

**Kept (`STRINGLET_UNSAFE`):** `TryLastIndexOfAsciiIgnoreCaseFramework`, as for `IndexOf`: one pass over the pinned string from the
end, four characters at a time, which checks for ASCII as it goes. Above 128 positions the text is checked for ASCII first. Two
rounds on net48, ns, after against before (string): 8 32 against 100-102 (129-132); 32 40-41 against 113-115 (255-258); 256 158-163
against 172 (1365-1379). A probe:

| | 8 | 32 | 128 | 256 | 2000 |
|---|---|---|---|---|---|
| no match | 21 / 61 (124) | 29 / 72 (209) | 72 / 123 (524) | 146 / 199 (941) | 1033 / 1121 (6621) |
| first character every 4 | 23 / 77 (124) | 57 / 154 (211) | 166 / 431 (524) | 318 / 812 (941) | 2406 / 5922 (6630) |
| accent at the end | 89 / 122 (68) | 157 / 198 (139) | 446 / 497 (423) | 846 / 913 (805) | 6211 / 6412 (6054) |
| accent at the start | 94 / 123 (66) | 192 / 214 (156) | 567 / 563 (489) | 974 / 1043 (942) | 7222 / 7436 (7063) |

`LastIndexOf` with `Ordinal` is level (up to 0.7 ns slower in the probe, level in the benchmark).

**Tried, not kept:**

- After 16 positions in long text, going on with the span search, as `IndexOf` does: 170 against 129 at 140 characters, 234 against
  200 at 256. The portable span search isn't vectorized backward, so the loop is faster at every length.
- No check for ASCII first in long text: 895 against 1033 for no match in 2000 characters, but 7939 against 7436 before the change
  with an accent at the start.

## IndexOf and Contains for text (ignoring case outside ASCII 1.65x string at 8)

**Kept (the search itself with `STRINGLET_UNSAFE`):**

- The overload with a range has no spans of its own any more, which .NET Framework cleared on every call, and
  `IndexOf(value, OrdinalIgnoreCase)` skips it.
- Ordinal searches, and `Contains(Stringlet)`, use the pinned search of `EnumerateSplit` (`FindPinned`) instead of the portable
  span's, which isn't vectorized for text.
- `FindPinned` goes back to its scan of 128 positions after a false hit, and leaves the rest of long text to the span search when
  false hits are less than 64 apart. Before, each false hit past the first 128 positions cost a call.

Two rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `IndexOf`, ordinal | 23 / 34 (61) | 28 / 41 (68) | 74 / 101 (162) |
| `Contains` | 22 / 31 (58) | 27 / 38 (66) | 73 / 99 (164) |
| `IndexOf`, ignoring case | 28 / 34 (116) | 37 / 43 (230) | 74 / 92 (1100) |
| `IndexOf`, ignoring case, accented | 79 / 87 (53) | 121 / 127 (96) | 555 / 546-622 (510) |

`EnumerateSplit` at a string: 32 207-209 against 218-223, 8 and 256 level. A probe of 2000 characters without the first
character sought: 168 against 560 (750). **Cost:** at 500 characters, false hits every 33 characters 255-264 against 232-236.

**Tried, not kept:**

- Only moving the ordinal span search out of line: ordinal text 41-42 against 35 at 8, for the extra call.
- Checking whether the sought text is ASCII before anything is pinned: ASCII searches 6-7 ns slower, accented ones not faster.
- In `FindPinned`: a call for each false hit past 128 positions (464 against 270 at 256 with a common first character); 16
  characters one at a time after a hit (304 against 239); the position of a hit from a multiplication instead of a loop of up
  to four (level at 8, 10% slower at 256); a count of false hits, or the position of the last character, in a local, which made
  the skipping loop slower at every length from 32 on (57 against 33 at 64).

What remains with an accent is about 25 ns: the ASCII search starts in vain (10 ns), and the rest is passing and checking the views.

## IndexOfAny and LastIndexOfAny for one to three characters (LastIndexOfAny 1.3x string at 8)

**Kept (`STRINGLET_UNSAFE`):** four characters at a time from the pinned string for the first 64 positions, then the span search:
`FindPinned` of `EnumerateSplit`, and `FindLastPinned`, the same backward. Two rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `IndexOfAny`, two characters | 10.7 / 17.5 (13.3) | 21 / 38 (40) | 120 / 123 (276) |
| `LastIndexOfAny`, two characters | 12.3 / 29.8 (22.3) | 23 / 40 (75) | 121 / 126 (476) |

In a probe, a match within four characters of the start takes 8-10 at any length, against 13 below 16 characters and 25-27 above.

**Tried, not kept:** the same for one character (`IndexOf(char)`, `LastIndexOf(char)`). string's own search is faster below 20
characters (8 7 against 10, 1 4 against 6.6) and the span search above 90 (256 32 against 56). Using it only from 20, or 40, to 90
gained 2-8 ns there, but the second choice of method cost 1-1.5 ns in longer text, and close matches between 20 and 40 took 9.6
against 4.7. What remains there against string, about 3 ns, is checking the view and working out the index in it.

## IndexOf, LastIndexOf and Contains ignoring case outside ASCII (1.2-1.6x string)

**Kept (`STRINGLET_UNSAFE`):** the searches went to string's own at the first character outside ASCII, of the text or the value.
Ignoring case, an ASCII character equals only its two forms, on every runtime (`AsciiEqualsOnlyItsTwoCasesIgnoringCase` tests it), so now
they look for the value's first ASCII character, wherever it stands in the value, and compare there. Other characters that differ are
asked of the runtime a pair at a time, and `IgnoreCasePairs` keeps the last answers: asking takes 43 ns. Only a value without an ASCII
character goes to string's search. Before the compare call, the last characters are checked in place. After a hit of the vectorized
search in long text, 128 positions are scanned again. Two rounds, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `IndexOf`, accented | 30 / 84-85 (53-56) | 40 / 120-122 (94) | 66-67 / 542-551 (524-532) |
| `IndexOf` | 26-27 / 28 (117) | 36-37 / 37 (229-232) | 63 / 75-76 (1089-1098) |
| `LastIndexOf` | 29-30 / 30 (130) | 37 / 40 (257-259) | 145-146 / 159-160 (1356-1387) |

`Replace` ignoring case takes this way too when the text to replace is ASCII, whatever the view holds; the benchmark is level.

In a probe, `LastIndexOf` with an accent at the end 24 against 75 at every length, and text of one letter with 2000 characters 7095 against
33946 (7983), since each hit cost a vectorized search before.

**Cost:** accented text where both characters fit at every fourth position and the value doesn't: `IndexOf` at 256 965 against 643 (584).

**Tried on the way:** without the check of the last characters: French text of 256 characters 558 against 342 with it (606 before); it costs
1-2 ns where the value is found at once.

## Splitting once at a string: TrySplitFirst, TrySplitLast, Before, After, BeforeLast, AfterLast (0.6-0.9x string at 8)

**Kept:** the first occurrence, ordinally, is searched as `IndexOf` does, in the pinned string and not in portable spans. For the last one
`LastIndexOfShort` reads text below 20 characters (30 since, see below) backward (`STRINGLET_UNSAFE`). A probe on net48, ns, after against before (string's
search and `Substring`), separator "=>":

| | 8 | 16 | 32 | 256 |
|---|---|---|---|---|
| `Before`, in the middle | 25 / 44 (66) | 26 / 45 (66) | 28 / 48 (72) | 50 / 78 (136) |
| `Before`, not there | 26 / 44 (47) | 28 / 50 (50) | 31 / 56 (56) | 82 / 115 (150) |
| `Before`, text of "=" | 31 / 101 (56) | 40 / 144 (73) | 71 / 219 (93) | 380 / 1275 (375) |
| `AfterLast`, in the middle | 23 / 42 (74) | 27 / 42 (76) | 50 / 44 (83) | 85 / 79 (155) |
| `AfterLast`, not there | 23 / 40 (63) | 29 / 42 (68) | 47 / 47 (84) | 116 / 118 (199) |

**Costs:** the last occurrence in 20 characters or more, 4 to 6 ns when it is there.

**Still open:** the last occurrence in long text full of the separator's first character, 1270 against string's 260 at 256.

**Tried on the way:** reading the last 32 positions backward before searching in vectors: 33 ns more in longer text without a match near
the end. The choice of search in `FindOrdinal`, which `Between` shares: 34 against 25 for `Before` at 8. One shared exit for both
searches of `TrySplitLast`: up to 5 ns more without a match.

## The limit between the loop and the span search for the last occurrence (`LastIndexOfScan`)

**Kept:** 30 instead of 20. Both forced at every length, 16 random texts in turn, ns, `LastIndexOfShort` / span `LastIndexOf`:

| `TrySplitLast` | 20 | 24 | 28 | 32 | 36 | 48 | 128 |
|---|---|---|---|---|---|---|---|
| one character, at the end | 13 / 32 | 13 / 32 | 13 / 32 | 13 / 32 | | 13 / 32 | 13 / 32 |
| in the middle | 19 / 35 | 20 / 35 | 21 / 35 | 22 / 35 | | 34 / 38 | 58 / 50 |
| not there | 30 / 35 | 32 / 36 | 34 / 38 | 36 / 39 | 39 / 40 | 48 / 44 | 88 / 69 |
| three characters, not there | 33 / 42 | 35 / 43 | 40 / 54 | 41 / 52 | 44 / 50 | 54 / 59 | 127 / 109 |

**Placement decides the last case:** another build of the same loop took 36 at 24, 40 at 28 and 48 at 36 without a match, the same in every run,
so the two cross anywhere from 25 to 37. A limit of 37 took 8 to 10 ns more in that build. With 30 the most lost is 4 ns, at 28 and 29,
and a match near the end gains 14 to 18. The old value came from timing 16, 20 and 32 only.

**Nearby thresholds:** none; no other one uses either search for the last occurrence of a string.

## IndexOf with OrdinalIgnoreCase in long text: when to leave the pinned scan

**Kept (`STRINGLET_UNSAFE`):** the scan goes on until 128 positions in a row don't hold the value's first ASCII character, and only then calls the
vectorized search. Before, text with more than 128 positions went to it after 16. The rows were stale. net48, 16 random texts in turn, ns, after
against before, looking for "key":

| | 128 | 200 | 400 | 1000 | 4000 |
|---|---|---|---|---|---|
| k or K at every tenth to twentieth character | 104 / 104 | 178 / 224 | 396 / 459 | 1184 / 1273 | 5638 / 5526 |
| the same, match at the end | 116 / 118 | 195 / 238 | 407 / 482 | 1197 / 1285 | 5635 / 5583 |
| no k | 65 / 64 | 104 / 98 | 180 / 181 | 413 / 409 | 1552 / 1554 |
| k in two of five | 472 / 462 | 872 / 878 | 2058 / 2084 | 5910 / 5850 | 25328 / 25030 |

**Tried, not kept:** the scan alone at any length: "no k" 468 against 419 at 1000. A limit of 64: 430 at 400 in the first row; 256: "no k" 431.

**Nearby thresholds:** `PinnedIgnoreCaseLimit` keeps its value, 128, with another meaning. `PinnedIgnoreCaseScan` = 16 is now only for a character
without case, which `IndexOf` finds much faster (4000 characters 237 against 1783 with the scan alone); no value near it was tried.
