# GetLineIndex and GetLinePosition: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Views near the start of their string (regression at 32)

GetLinePosition at 32 had gone from 42 to 64 ns. Bisected: f17d847 added the scalar path for short prefixes (49.5 ns),
d8d3617 made it index a portable span, a call per character here (57 ns), and later commits that touch no line code
moved it between 55 and 72 (probably code layout).

**Kept (`STRINGLET_UNSAFE`, 8b72cfb), then replaced by the next entry:** the short loops read the pinned string.
GetLinePosition 32 41.0-41.3 against 63.5 ns; GetLineIndex 32 22.0-22.4 against 38.1-38.9, 8 3.1 against 4.9.

## Every length (GetLineIndex 286-290 ns at 256)

Past 32 characters both members made one portable `IndexOfAny` call per line.

**Kept (`STRINGLET_UNSAFE`):** the pinned loops now run at every length and skip eight characters at a time while all are
above `\r`. GetLineIndex counts the `\n`s of a group without `\r` arithmetically. Two rounds on net48 against the
committed code, ns (the benchmark's lines are about five characters long):

| | Committed code | Now |
|---|---|---|
| GetLineIndex at 8 (view at 0) | 3.0 | 3.6 |
| GetLineIndex at 32 | 22.1 | 18.0-18.3 |
| GetLineIndex at 256 | 287.5-287.8 | 133.9-138.2 |
| GetLinePosition at 8 | 13.7-13.8 | 10.9-11.0 |
| GetLinePosition at 32 | 41.1-41.5 | 27.6-27.8 |
| GetLinePosition at 256 | 309-319 | 235-236 |

A Stopwatch probe of GetLineIndex over other line lengths, 250 characters before the view: 40-character lines 69 against
151 ns, 80-character 61 against 133, five-character `\r\n` lines 255 against 286. Slower only for `\r\n` in the first
eight characters (16.5 against 13.7).

**Tried in the probe, not kept:**
- The plain scalar loop at every length: 157 against 325 ns with five-character lines, but slower than the `IndexOfAny`
  calls on ordinary text (4000 characters: 3050-3170 against 1990 ns with 40-character lines). The benchmark alone would
  not have shown this.
- Skipping four at a time: 12% slower than `IndexOfAny` with 80-character lines at 4000.
- Skipping eight, then four one by one, for GetLineIndex: 26-28 against 22 ns at 32, as nearly every group of short lines
  holds a break. GetLinePosition keeps it: it needs the last break's position, and gains at every length.
- Counting every group arithmetically without the skip: 135 ns at 250 whatever the lines, against 55-65 with the skip on
  40- to 80-character lines.

## GetLinePosition with short lines (1.6x string at 32 and 8), and \r\n

**Kept (`STRINGLET_UNSAFE`):** both members share one loop, `CountLines`, inlined into each. It counts `\r\n` and `\r`
arithmetically too, where it went one character at a time, and keeps the bits of the last breaks, from which `GetLinePosition`
gets the last line's start without a loop. A view at the start of its string returns at once. Two rounds on net48, ns, after
against before (string): `GetLinePosition` 8 8.8 against 10.9 (7.3), 32 22.1 against 28.5 (18), 256 142-144 against 237-239 (323);
`GetLineIndex` level. A probe, `GetLinePosition` then `GetLineIndex`:

| | 60 characters before | 2000 before |
|---|---|---|
| 5-character lines, `\n` | 39 / 70, 34 / 34 | 1084 / 1807, 1029 / 1016 |
| 5-character lines, `\r\n` | 54 / 76, 50 / 70 | 1629 / 2142, 1602 / 2188 |
| 0-69 characters, `\n` | 20 / 20, 17 / 17 | 559 / 527, 533 / 538 |
| 0-69 characters, `\r\n` | 23 / 20, 19 / 23 | 690 / 676, 715 / 963 |
| 40 characters, four tabs | 26 / 46, 22 / 22 | 765 / 1137, 780 / 782 |

**Cost:** `GetLinePosition` 1-3 ns in text with one break or none in the first 60 characters, and 11% at 2000 with 43-character
`\r\n` lines.

**Tried, not kept:** counting first and then looking back for the last break one character at a time: 7-15 ns slower where the
last line is short of a break by a few characters, and with a long last line that has tabs, which the skipping can't tell from
breaks, 5088 against 1580 at 2000.

## The limits without `STRINGLET_UNSAFE`

**Kept:** `ShortLineIndexPrefix` 12 and `ShortLinePositionPrefix` 6 instead of 32 for both, which was guessed. Both ways forced in a build without the symbol,
net48, lines of 40 characters or none before the view, ns, loop / `IndexOfAny`: index 10 18.7 / 19.0, 12 20.5 / 19.3, 16 31 / 21, 32 52 / 28; position 4
15.5 / 15.4, 6 19.2 / 15.8, 16 40 / 20, 32 66 / 27. Lines of 3 characters cross from 10 to 12 in the position.

The two are one pair of algorithms each. With the symbol neither is used. .NET 6 compiles them as well, and was not measured.
