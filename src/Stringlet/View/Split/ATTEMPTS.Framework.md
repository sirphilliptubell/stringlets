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

**Still open:** splitting longer text by two or three characters: about 1.5x string on words from 128 characters on.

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

**Still open:** `EnumerateSplit` is about 1.9x string at 8 (2.1x by ", "); most of it is building the enumerator.
