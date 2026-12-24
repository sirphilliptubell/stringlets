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
