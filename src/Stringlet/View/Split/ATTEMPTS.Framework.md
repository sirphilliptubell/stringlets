# Split and EnumerateSplit: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Split to an array, without options (2.2x string at 8 by one character, 3.7x by ", ", 4.0x by two characters)

**Kept (`STRINGLET_UNSAFE`):** below 72 characters, `SplitPinned` reads the pinned string twice: it counts the separators,
then fills an array of exactly that size. This skips the enumerable, the position buffer and an `IndexOf` call per piece.
Benchmarks in ns, two rounds, after against before (string):

| | 8 | 32 | 256 (unchanged path) |
|---|---|---|---|
| `Split(' ')` | 40-41 / 91-93 (38-42) | 93-96 / 188-192 (142-161) | 730-732 / 707-721 (1051-1126) |
| `Split(' ', ',')` | 37-38 / 140-142 (34-36) | 161-168 / 387-400 (173-182) | 1782-1869 / 1793-1797 (1233-1575) |
| `Split(", ")` | 48 / 129-142 (34-38) | 149-152 / 233-240 (208-246) | 1036-1037 / 987-991 (1359-1430) |

At 256 `Split(", ")` read 5% slower, but the probe below showed longer text level (words 1045 / 1053, best of four), so
that reads as noise.

**The threshold.** A probe with 16 random texts in turn (so the branch predictor can't learn one), best of three rounds, ns,
before against after:

| Text | Length | Split(' ') | Split(' ', ',') | Split(", ") |
|---|---|---|---|---|
| words of about 6 | 64 | 264 / 238 | 604 / 346 | 373 / 295 |
| | 128, loops forced | 407 / 435 | 1024 / 653 | 602 / 550 |
| pieces of about 60 | 72 | 139 / 122 | 244 / 186 | 187 / 147 |
| | 79 | 145 / 137 | 263 / 194 | 197 / 208 |
| | 128, loops forced | 180 / 230 | 342 / 411 | 243 / 326 |
| no separator | 64 | 105 / 78 | 181 / 86 | 154 / 80 |

Text with few separators decides it: there `IndexOf` is vectorized and beats any loop. At 72 the loops
win on every kind; at 79 `Split(", ")` already loses 5-8% on pieces of about 15 and 60 characters.

**Tried, not kept:**

- The loops at every length: 256 characters of words 916-919 ns against 703-710 for one character and 1135-1153 against
  990-1005 for ", " (both benchmarks), and pieces of about 60 characters 648 against 235.
- Collecting the separators of each 64-character block without a branch per character: at 256, words split by two characters
  1273 against 1728 for the loops, but by one character no better (985 against 970), and slower than the loops on text with
  few separators.

## EnumerateSplit (2.8x string at 8 by one character, 3.2x by ", "), and Split's short path again

**Kept (`STRINGLET_UNSAFE`):**

- `FindPinned` finds the next separator in the pinned string, four characters at a time, for up to 128 characters (64 for
  two or three separators), then goes on with `IndexOf` over the same pinned pointer. Getting a portable span over the
  string was most of the cost per piece.
- The enumerable is built in the caller, from views passed by reference: about 17 ns less per loop. Inlining alone, with the
  views by value, gained nothing.
- `Split`'s longer path is out of line (`SplitLong`), so its short path has no large locals to clear: 12-20 ns less.

Two rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `EnumerateSplit(' ')` | 72 / 96-98 (38) | 136-138 / 191-198 (146-159) | 775-814 / 1050-1053 (1021) |
| `EnumerateSplit(", ")` | 76-79 / 114-115 (35-37) | 212 / 330 (199-230) | 1164-1195 / 1792 (1316-1378) |
| `Split(' ')` | 19-20 / 38-42 (35-39) | 67-82 / 84-90 (133-159) | level |
| `Split(' ', ',')` | 21-23 / 33-35 (33-39) | 124-136 / 154-168 (163-181) | level |
| `Split(", ")` | 30-32 / 47-51 (33-40) | 134-136 / 141-147 (198-216) | level |

A probe with 16 random texts in turn gained on every kind of text at every length up to 2000 characters, but for one: a long
text without the separator, searched for one character, takes 7-13 ns more (256 characters 126 against 119).

**Tried, not kept:**

- Going on with the portable `FindSeparator` after the first 32, 64 or 128 characters: long text without a separator 9-19 ns slower.
- Other lengths for the one-character scan. 32 and 64 lose 15-35% on pieces of about 60 characters (2000 characters 1520-1776
  against 1321); 80-112 fall between. A shorter first scan (64) did not help text without a separator.
- Reading eight characters at a time: no better than four.
- The same inlining and by-reference views on .NET 8 and .NET 10: `EnumerateSplit` level, but `Split(' ', ',')` 10-20% slower at 32.
- A small forwarding method in the shared `MoveNext`, even with `AggressiveInlining`: `EnumerateSplit(' ')` on .NET 8 went from 50 to
  70 ns at 32 characters and from 225 to 365 at 256. The choice is made at the call sites instead.

## Split at several strings (6x string at 8, 2.3x at 256; no reference benchmark)

**Kept (`STRINGLET_UNSAFE`):** `Split(string[], None)` reads the pinned string twice, as the splits at one separator do, at every
length. One 64-bit test on `c % 64` of the separators' first characters passes over most positions; the others are compared with
each separator in order. Before, the enumerator searched for each separator with a span. A probe on net48, ns, after against before
(string):

| | 8 | 32 | 256 | 2000 |
|---|---|---|---|---|
| one separator, "ab, cd; " repeated | 68 / 419 (67) | 154 / 663 (184) | 804 / 3392 (1004) | 5793 / 21512 (7355) |
| two | 82 / 497 (89) | 199 / 955 (258) | 1174 / 6352 (1714) | 8447 / 42353 (13020) |
| six | 103 / 555 (130) | 251 / 1191 (468) | 1566 / 8238 (3344) | 11197 / 56350 (26027) |
| six, nothing found | 68 / 293 (98) | 97 / 665 (374) | 488 / 3922 (2841) | 3442 / 29283 (21926) |

**Not done:** `Split(Stringlet[])`, a count, and `RemoveEmptyEntries` still go through the enumerator.

## Split with a count, without empty pieces, and at white-space (2-3x string at 8; no reference benchmark)

**Kept (`STRINGLET_UNSAFE`):** `FillPieces` reads the pinned string once to count the pieces and once to write them, for one to three
characters or white-space, with `None` or `RemoveEmptyEntries` and any count of 2 or more. After 32 characters without a separator
it goes on with the vectorized `IndexOf`. `Split()` binds to the overload for a span and now gets there too. A probe on net48, ns, after
against before (string), "Words of text; " repeated:

| | 8 | 32 | 64 | 256 |
|---|---|---|---|---|
| `Split(' ', RemoveEmptyEntries)` | 56 / 132 (64) | 153 / 218 (162) | 302 / 329 (288) | old path |
| three characters, `RemoveEmptyEntries` | 60 / 186 (69) | 230 / 373 (232) | 429 / 553 (393) | old path |
| `Split()` | 61 / 163 (70) | 192 / 296 (211) | 343 / 444 (370) | old path |
| `Split(' ', 2)` | 33 / 143 (59) | 34 / 214 (94) | 36 / 276 (152) | 33 / 689 (422) |

**Limits** (`PinnedSplit`, `PinnedSplitAny`, `PinnedSplitWhiteSpace`): from 72, 128 and 256 characters the array builder was level or
faster, most of all with few separators (512 characters without one: 326 against 652). A count of up to 16 has no limit.

**Tried, not kept:** the scan inside `FillPieces`, whose arguments don't fit in registers: 1186 against 378 for 256 characters
without a separator, 1698 against 1111 for words.

**Placement:** the reference benchmarks read 1-2 ns more at 8 and 5-12 ns more at 32 for `Split(char)`, `Split(char[])` and
`Split(string)`, twice, though the methods that split are the same IL in both builds and all of `Split(string)` is. In a probe, one
and the same build gave 102 to 120 ns for two separators at 32, depending on which other member was compiled first, and either build
could be the faster. Differences of that size in these three say nothing by themselves.

## Split to an array at one to three characters, longer text (1.5x string at 256 by two characters)

**Kept (`STRINGLET_UNSAFE`):** `SplitCounted` counts the separators in vectors (`Vector<ushort>`, which `System.Memory` brings along),
so the array has its exact size without a buffer of positions. Pieces of 8 characters or less on average are then found with a loop,
longer ones with `IndexOf`. `Split(char[])` with one character gets the short path too, which it had never taken. A probe on net48
with 16 random texts in turn, ns, after against before (string):

| Pieces of about | separators | 72 | 256 | 2000 |
|---|---|---|---|---|
| 2 | one | 357 / 624 (540) | 1168 / 1793 (1864) | 9215 / 13531 (14378) |
| | two | 354 / 867 (571) | 1161 / 2568 (1927) | 8658 / 19728 (14900) |
| 6 | one | 216 / 352 (342) | 655 / 843 (1148) | 5014 / 7034 (8650) |
| | two | 217 / 511 (354) | 668 / 1318 (1163) | 4972 / 9304 (8922) |
| 15 | one | 144 / 262 (229) | 360 / 503 (744) | 2971 / 3284 (5630) |
| | two | 148 / 341 (237) | 375 / 750 (781) | 2890 / 4428 (5855) |
| 30 | one | 114 / 220 (188) | 227 / 355 (586) | 1643 / 1831 (4384) |
| | two | 124 / 266 (196) | 262 / 523 (607) | 1976 / 2754 (4558) |
| no separator | one | 40 / 156 (126) | 48 / 173 (377) | 191 / 271 (2801) |

`Split(char[])` with one character at 8: 20-42 against 130-189 (31-74).

**The limits.** Against the two loops of `SplitPinned`: for one character the vectors win from 48 on (words 143 against 166, no separator
level), for two or three from 40 on (125 against 175; no separator 60 against 52).

**Tried on the way:**
- `IndexOf` through `IndexOfPinned`, a call and a new span each time: 4158 against 2971 for 2000 characters in pieces of 15.
- The loop for pieces of up to 32: 540 against 291 for 256 characters in pieces of 20.

**Not done:** a count keeps its limits. `RemoveEmptyEntries` has a section below.

## Split to an array at a pair of characters, longer text

**Kept (`STRINGLET_UNSAFE`):** the same for a string of two different characters, such as `", "`: no two of them overlap, so a vector
compare of both characters counts them exactly. Here `IndexOf` takes over from 16 characters a piece. A probe on net48, ns, after
against before (string):

| Pieces of about | 40 | 72 | 256 | 2000 |
|---|---|---|---|---|
| 3 | 135 / 217 (322) | 203 / 535 (561) | 653 / 1490 (1906) | 4545 / 10889 (14343) |
| 6 | 125 / 188 (265) | 180 / 426 (452) | 495 / 1059 (1441) | 3564 / 7367 (10870) |
| 15 | 104 / 152 (198) | 140 / 286 (317) | 426 / 639 (1008) | 3136 / 3691 (7466) |
| 60 | 92 / 98 (139) | 109 / 200 (222) | 231 / 354 (677) | 1401 / 1546 (4891) |
| no separator | 65 / 70 (96) | 67 / 163 (153) | 77 / 223 (477) | 169 / 690 (3526) |

**The limit of 40:** at 32, pieces of 30 or more cost 7 to 11 more. **`IndexOf` from 8 a piece:** pieces of 10 at 256 603 against 406.

**Not done:** longer separators and pairs like `",,"`, where matches can overlap.

## EnumerateSplit: a MoveNext of its own (1.9x string at 8, 2.2x by ", ")

**Kept (`STRINGLET_UNSAFE`):** `MoveNext` holds only the loop for unlimited pieces without trimming, now also for text and for an array
of characters. Everything else is in `MoveNextGeneral`, out of line, so its locals aren't cleared for each piece. **Kept on every
runtime:** the three kinds of separator array share one field, so the enumerable and the enumerator are 16 bytes smaller. Two rounds on
net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `EnumerateSplit(' ')` | 63 / 71 (36-38) | 114 / 138-139 (142-149) | 639-641 / 758-760 (1042-1071) |
| `EnumerateSplit(", ")` | 70-73 / 79-80 (35-37) | 132-134 / 209-213 (196-204) | 743-746 / 1173-1191 (1277-1334) |

A probe with 16 random texts in turn gained on every kind of text: words of 256 characters by two characters 1540 against 2150 (1271),
by text 922 against 1377 (1439). White-space and a count are level, a count in 2000 characters up to 14 ns slower.

The smaller structs alone gave 5 to 7 ns at 8 on net48. .NET 8 gained about 1 ns at 8, and .NET 10 was level. At 256 .NET 8 read
572-576 against 555-565 by text, with the same `MoveNext`.

**Tried on the way:** text left in the general path behind the new `MoveNext`: 1295 against 1185 at 256, for the extra call.

**Still open:** at 8 the rest is building the enumerator, about 60 ns for a text without pieces.

## Split at one to three characters without empty pieces (two: 1.3x string at 32, 1.7x at 2000; no reference benchmark)

**Kept (`STRINGLET_UNSAFE`):** `SplitNonEmpty` counts in vectors where pieces start, at a character that isn't a separator and follows one,
and then fills the array in one pass. `FillPieces` ran twice, with a call for each piece. A probe on net48 with 16 random texts in turn,
ns, after against before (string), words of about 6 characters:

| | 8 | 32 | 72 | 128 | 256 | 2000 |
|---|---|---|---|---|---|---|
| two separators, " " | 52 / 67 (70) | 137 / 211 (196) | 210 / 438 (371) | 344 / 791 (635) | 622 / 1389 (1187) | 4380 / 9953 (9140) |
| two separators, ", " | 60 / 87 (81) | 156 / 267 (208) | 241 / 574 (427) | 418 / 1039 (690) | 771 / 1853 (1295) | 5852 / 13734 (9736) |
| one separator | level | level | 223 / 337 (362) | 359 / 495 (622) | level | level |

**The limits.** Two or three separators: any length. One separator: from 48 to 191. Below, short words gain (188 against 306 at 32) but text
without a separator loses (95 against 75); above, the array builder is faster with long pieces (2000 characters in pieces of 60: 1026
against 1486).

**Costs:** two separators that don't occur: 8 to 10 ns more at 16 to 32 characters, 1170 against 927 at 2000 (string 2800). `Split(' ', 4)`
up to 5 ns more at 32 and 47.

**Tried, not kept:** a vector loop of its own for one character, passing over vectors without a separator, and a flag in place of reading
the character before in the rest of the text. One character at 2000 went from 1486 to 1281 (still behind), but 16 to 48 characters took
10 to 30 ns more.

## Split at a string without empty pieces (3x string at 8; no reference benchmark)

**Kept (`STRINGLET_UNSAFE`):** below `PinnedSplit` (72) characters `SplitNonEmptyText` reads the pinned string twice, as the split that keeps
empty pieces does. This had only had the general path. A probe on net48, ns, after against before (string), separator ", ":

| | 8 | 16 | 32 | 48 | 71 |
|---|---|---|---|---|---|
| words of about 6 | 27 / 122 (51) | 42 / 141 (90) | 92 / 186 (168) | 126 / 214 (222) | 165 / 246 (287) |
| no separator | 24 / 109 (33) | 32 / 113 (54) | 63 / 122 (83) | 87 / 132 (111) | 109 / 145 (151) |

**Tried on the way:** the check in `Split(Stringlet, StringSplitOptions)` itself: `Split(string)` without options took 32 against 27 at 8 and
135 against 123 at 32 in the benchmark. In `SplitLong`, which is out of line, it takes 26-27 and 120.

**Placement again:** `Split(char)`, whose code is the same, read 69 against 62 at 32.

## The limits before the array builder (`PinnedSplit`, `PinnedSplitText`, `PinnedSplitCount`)

**Kept:** `PinnedSplit` (72) stood between three pairs of methods that cross at different lengths, so it is three limits now. Both sides forced
at every length, 16 random texts in turn, ns, pinned / array builder:

| At a string, no options | 72 | 80 | 86 | 96 | 128 | 256 |
|---|---|---|---|---|---|---|
| ",", pieces of 6 | 347 / 429 | | | 460 / 520 | 592 / 648 | 1222 / 1184 |
| ",", pieces of 20 | 232 / 251 | 262 / 265 | 273 / 267 | 306 / 291 | 392 / 328 | 792 / 544 |
| ",", pieces of 60 | 138 / 168 | 147 / 181 | 165 / 185 | 230 / 203 | 282 / 221 | 653 / 325 |
| not there | 64 / 147 | | | 76 / 153 | 92 / 167 | 158 / 204 |

| At a string, `RemoveEmptyEntries` | 48 | 64 | 72 | 96 | 128 | 256 |
|---|---|---|---|---|---|---|
| ", ", pieces of 6 | 208 / 322 | 251 / 377 | 283 / 421 | 378 / 510 | 496 / 620 | 1021 / 1117 |
| ", ", pieces of 60 | 112 / 143 | 151 / 177 | 159 / 171 | 207 / 208 | 266 / 227 | 517 / 331 |
| not there | 108 / 131 | 134 / 144 | 145 / 149 | 181 / 156 | 229 / 169 | 423 / 204 |

| At one character, a count of 100 | 32 | 40 | 44 | 48 | 64 | 72 |
|---|---|---|---|---|---|---|
| pieces of 2 | 316 / 309 | 370 / 364 | 409 / 370 | 436 / 397 | 580 / 490 | 668 / 549 |
| pieces of 6 | 180 / 191 | 218 / 210 | 226 / 214 | 256 / 239 | 342 / 273 | 389 / 304 |
| pieces of 20 | 104 / 140 | 137 / 154 | 151 / 157 | 158 / 164 | 202 / 180 | 230 / 193 |
| not there | 72 / 103 | 112 / 106 | 113 / 102 | 117 / 107 | 134 / 111 | 134 / 113 |

- At a string, `PinnedSplitText` is 86, where pieces of 20 to 40 cross.
- Without the empty pieces it stays 72: text without the separator crosses at 73, though words would gain past 256.
- At one character with a count, `PinnedSplitCount` is 48. The kinds of text cross from 33 to 50, and from 48 `SplitNonEmpty` takes text without a
  count, so a lower limit would send 44 to 47 characters of that to the array builder.
- One character in an array goes to the array builder through the enumerable, which costs about 40 ns more, so 72 stays. Pieces of 2 cross at 49,
  of 6 at 57, longer ones past 72 (not there at 72: 124 / 151).

**Nearby thresholds:** `PinnedSplitText` and `PinnedSplitCount` are new and were 72. `CountedSplit`, `CountedSplitAny` and `NonEmptySplit` come
before these in the chain, and `PinnedSplitAny` and `PinnedSplitWhiteSpace` are for other separators; none was re-swept. `PinnedSplitScan` is
where text without a separator jumps in the last table, and was not varied.

## Split at the characters of an array, without options or a count

**Kept (`STRINGLET_UNSAFE`):** `Split(char[], StringSplitOptions.None)` goes where `Split(params char[])` goes: two loops, and `SplitCounted` from 40
characters. It had gone to `FillPieces`, and from 72 or 128 characters to the enumerable and the array builder. Two rounds, 16 random texts in
turn, ns, after against before:

| Pieces of about | separators | 8 | 32 | 48 | 64 | 128 | 256 | 2000 |
|---|---|---|---|---|---|---|---|---|
| 2 | one | 51 / 95 | 200 / 314 | 218 / 445 | 271 / 577 | 510 / 994 | 963 / 1901 | 7795 / 13767 |
| 6 | one | 39 / 64 | 159 / 182 | 156 / 248 | 194 / 347 | 338 / 524 | 677 / 920 | 4811 / 7142 |
| | two | 37 / 77 | 157 / 219 | 146 / 312 | 182 / 402 | 317 / 757 | 639 / 1375 | 4582 / 9604 |
| | three | 37 / 80 | 156 / 220 | 152 / 316 | 188 / 413 | 331 / 829 | 670 / 1442 | 4635 / 9995 |
| 20 | one | 21 / 45 | 98 / 108 | 100 / 145 | 119 / 184 | 175 / 291 | 315 / 426 | 2586 / 2633 |
| not there | one | 21 / 44 | 49 / 67 | 55 / 110 | 56 / 131 | 60 / 170 | 71 / 174 | 217 / 260 |
| | two | 20 / 55 | 48 / 108 | 53 / 162 | 56 / 173 | 61 / 215 | 71 / 267 | 218 / 941 |

**Nearby thresholds:** `CountedSplitAny` serves more calls now, so it was swept again and kept at 40. Both sides forced, three kinds of piece and
none, every 2 to 4 characters from 24 to 64, ns, loops / `SplitCounted`:

| One character | 24 | 32 | 38 | 40 | 44 | 48 | 64 |
|---|---|---|---|---|---|---|---|
| pieces of 6 | 114 / 101 | 159 / 113 | 178 / 129 | 190 / 138 | 205 / 148 | 233 / 150 | 304 / 184 |
| pieces of 60 | 40 / 61 | 57 / 62 | 59 / 63 | 77 / 70 | 91 / 77 | 95 / 74 | 151 / 85 |
| not there | 41 / 61 | 49 / 57 | 56 / 61 | 57 / 62 | 60 / 65 | 63 / 58 | 77 / 60 |

Pieces of 60 decide: they cross at 39. Words cross below 24, and text without the separator at 48, which pays 5 ns from 40 to 47. Two characters
read the same. `PinnedSplit` and `PinnedSplitAny` keep their values, but for an array they now matter only with a count above 16;
they were not swept again for that.

## Split with a count above 16, and at white-space

**Why:** `PinnedSplit` for an array, `PinnedSplitAny` and `PinnedSplitWhiteSpace` were marked stale or doubtful. Measured on net48 with 16 random texts in turn, both ways forced at every length, then the finished build against the one before it.

**Kept (`STRINGLET_UNSAFE`):** with a count above 16 and no options, one to three characters are split by `SplitCounted`, which stops filling at the
count. ns, after against before, count 99:

| Pieces of about | separators | 16 | 24 | 48 | 192 | 512 |
|---|---|---|---|---|---|---|
| 2 | one, array | 153 / 164 | | 215 / 458 | | 1088 / 3336 |
| 6 | one | 93 / 94 | 99 / 133 | 145 / 240 | 466 / 638 | 1170 / 1617 |
| | two | 120 / 138 | 106 / 182 | 154 / 322 | 468 / 1080 | 1104 / 2630 |
| 20 | one | 49 / 48 | 79 / 69 | 106 / 165 | 239 / 311 | 568 / 636 |
| not there | one | 42 / 42 | 62 / 45 | 61 / 107 | 71 / 121 | 92 / 131 |

Few separators cost 10 to 17 more from 24 to 31, where words gain 34. With 17 pieces asked for of 16000 characters of words: 1652 against 41643.

- An array of one character goes where that character by itself goes, without the enumerable.
- White-space is split by `FillPieces` at any length instead of below 256: pieces of 6 1285 against 1385 at 256 and 9546 against 10258 at 2000, of
  20 2379 against 3694 at 1024, none 1172 against 3481. Pieces of 2 lose 6 to 18% from 128 on.

**Tried, not kept:** a limit on the length for each piece asked for (64), as the count reads all of the text. The array builder reads all of it as
well, so it lost at every length up to 16000. `SplitCounted` from 40, as without a count: words of 24 to 39 characters took 1.4 times as long.

**Nearby thresholds:** `CountedSplitCount` = 24 is new. `PinnedSplitCount` went from 48 to 56 and is now only for `RemoveEmptyEntries` with a count, and
`PinnedSplitAny` was swept again for that and kept at 128. `PinnedSplitWhiteSpace` is gone. `PinnedSplit` is left for a string without the empty
pieces, whose two ways didn't change. `PinnedSplitFew` was not swept: a count of up to 16 reads only the start of the text.

**How steady:** short text read 5 to 13 slower until one test skipped all the new checks for it.

**Open:** `RemoveEmptyEntries` with a count could count in vectors too.
