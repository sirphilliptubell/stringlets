# Thresholds

Every length (or count) at which a member changes from one algorithm to another. A threshold is only right for the two algorithms
it was measured between, so when one of them changes, sweep the threshold again and update its row. The `perf-loop` skill
("Thresholds") has the procedure. To find the rows a change touches, search this page for the name of the method you changed.

**Chosen** says how good the evidence is:

- *swept*: both algorithms measured in single steps around the value.
- *coarse*: both measured on each side, in steps of about 4 or more, so the exact crossover isn't known.
- *tried*: a few values of the limit were compared.
- *bracketed*: measured only well below and well above, and the value picked in between.
- *guessed*: no measurement of the value was found.
- *structural*: the value follows from the algorithm (characters per register, for example), not from a crossover.

**State** is *ok*; *stale* when a side changed after the measurement, with the commit; or *doubtful* when the measurement itself doesn't
support the value for every runtime or kind of text. Rows that are guessed, stale or doubtful are the ones worth sweeping next.

How a value was arrived at, and which nearby thresholds were changed, re-swept or left alone with it, is in the member's attempt log.

Times are ns. ".NET Framework" means the netstandard2.0 build, mostly with `STRINGLET_UNSAFE`. "Set by" is the commit that introduced
the value, with the code that was measured. Limits that only size a cache or a pool are left out, and so are
loops that step 4, 8 or 16 characters at a time because of the register width.

## Shared helpers

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ConcatHelpers.Short` = 16 | .NET 8+ (`Remove` and `PadRight` .NET 10+); each part's length; 16 is short | `CopyShort`, two overlapping loads and stores / the runtime's copy | structural, probed on both sides | `Concat` 16+16: .NET 8 20.1 against 23.0, .NET 10 18.5 against 21.4 | 273731f, 66aae8b, 6263730, 4bf337d | ok. The gain is still full at 16, so a wider `CopyShort` could pay further |
| `CopyShort` steps 2, 4, 8 | .NET 8+; part length; the value uses the wider load | char / `uint` / `ulong` / `Vector128` | structural | none for the single steps | 273731f | ok |
| `PinnedCopy.ShortCopy` = 15 | .NET Framework; characters in one part; 15 is short | loop, four at a time / `Buffer.MemoryCopy` | tried: 32, 15 | `Concat` of three, parts of 24 and 32: 47, 48 with 15; 49, 53 with 32 | f089251 | ok. Same two methods as `ShortJoinCopy`, `ShortReplaceCopy` and `FormC.Copy`, which use other values |
| `StringFactory.StackLimit` = 256 | all; characters; 256 is on the stack | stack buffer / rented array | guessed | none | 1cbd6be | ok |

## Casing

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortCasing` = 44 | .NET 8; view length; 44 is short; only cultures with tables | `ChangeCaseShort` / `ChangeCase` | swept, every 1 to 4 | ASCII words 44 29/31, 48 32/31; last accent 44 31/45, 64 39/49; Greek 44 165/166 | measured at f88d8ea with the culture instance passed on | ok. ASCII that changes decides; accented Latin text would gain past 64 |
| `ShortCasing` in `ToString(Casing)` | .NET 8; view length; invariant casing | `ToUpperInvariant`, `ToLowerInvariant` / first change, then `CasingCore.Convert` | coarse | ASCII 44 37/53, 64 45/56 | measured at f88d8ea | ok. By itself it would be above 64 |
| `LongCasing` = 16 | .NET 8+; source length; 16 is long | culture tables / an `Ascii` pass, then the tables | tried: 32, 16; probed at 8 to 40 | ASCII, .NET 8: 15 28.4, 16 21.8 | 339d781 | ok. Text with only a last accent is 8-9 slower at 16 than at 15 |
| 8 characters in `Stringlet.OrdinalCasing.cs` | .NET 8+; view length; 8 is long | `ChangeCaseOrdinalShort` / `ChangeCaseOrdinal` | structural, probed on both sides | `ToLowerOrdinal` at 8: .NET 8 21.0 against 27.0, .NET 10 19.0 against 22.3 | 10ed3cc | ok |
| `RuntimeAfter` = 16, `RuntimeRest` = 48 | .NET 8+; ASCII characters done, and characters left | `Vector128` blocks / `System.Text.Ascii` | tried: after 16 from the start, after 64, 16 with 48 left | .NET 10, accent first, 256: 89 against 104 before; after 64: 127 against 102 before | 10ed3cc | ok. 48 was not varied by itself; `CultureCasing.Convert` (4c921d2) uses them without a check of its own |

## Concat, Join, Format

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortJoinCopy` = 16 | .NET Framework; characters in one part; 16 is short | loop, four at a time / `Buffer.MemoryCopy` | swept, every 4 | three parts (loop / copy): 16 47/48, 24 51/56, 32 57/54; 50 parts: 16 511/530, 24 499/497, 28 545/527 | measured at ac32a6c; `ShortReplaceCopy` moved in the same sweep | ok. Crosses from 24 to 32, but a build with 24 was no faster, so it stays |
| separator of 1 or 2 in `Join` | all; separator length | direct stores / a copy | guessed, as the usual separators | ", " .NET 8 at 8: 36 against 46 | 24f4327, 129e4d7 | ok, 3 and more not tried |
| `LongFormat` = 64 | .NET 8+; length of the format; 64 is long | `string.Format` on a copy / `FormatPlain` | bracketed: 32, 256 | .NET 10 (`FormatPlain` / `string.Format`): 32 57-59/51-57, 256 108-122/149-164 | ac4774f | ok. Depends on the arguments: a string argument gained at short lengths too |
| `MaxFormatItems` = 16 | .NET 8+; items in the format; 16 is few | `FormatPlain` / `string.Format` | guessed: size of a stack buffer | none | ac4774f | ok |

## Normalize

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `WideAsciiFrom` = 32 | .NET Framework; view length; 32 is long | 8 characters at a time / 16 at a time | coarse: limits 16, 32, 48, 64 at every 8 characters | at 32 to 40: 7.1-7.5 with 32, 8.0-8.5 with 48 | 4e95744 | ok, ASCII words only |
| `FormC.Copy`, 32 | .NET Framework; characters to copy; 32 is long | loop, four at a time / `Buffer.MemoryCopy` | tried: 16, 32 | a mark every 20, 1024 characters: 2160 with 16, 2270 with 32; every 12 level | measured at ac32a6c, with the next row | ok, within 5% |
| `FormC.IndexOfNotBelow`, 32 | .NET Framework; characters left; 32 is long | 4 at a time / 16 at a time while ASCII | tried: with and without the wide step | 1024 characters (with / without): a mark every 3 9258/8812, every 6 5737/5579, every 20 2270/2427, every 100 585/841 | measured at ac32a6c, with the row above | ok. Up to 5% slower where nearly every letter has a mark |

## Replace

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortReplacePrefix` = 256 | .NET 8+; index of the first match; 256 is short | one pass over everything / copy the start, then replace the rest | coarse: 16 to 2000 | 200 characters after the match (one pass / copy): .NET 8 256 79/82, 512 124/123; .NET 10 256 70/75, 512 126/121, 2000 485/323 | measured at ac32a6c, alone | ok. Level from 256 to 512 |
| `ShortReplaceChar` = 12 | .NET 8+; view length; 12 is short | `ReplaceCharShort` / `ReplaceChar` | coarse: 8, 12, 16, 20 | .NET 10, one match, new value of two (loop / other): 12 52/63, 16 61/60, 20 73/63 | bee8daf | ok. With many matches the loop won up to 32 |
| `ShortReplacement` = 2 | .NET 8+; length of the new value | as above, both must hold | bracketed: 0, 2, 10 | new value of ten, half matching at 8, .NET 10: loop 129, other 110 | bee8daf | ok, 3 to 9 not measured |
| new value of 1 or 2 | all; length of the new value; also `ReplaceLineEndings` | direct stores / a copy for each match | bracketed: 1 and 2 against a copy | 256, " " to ", ": .NET 8 346-356 against 490-498 | a47649e, 019702c | ok, 3 and more not tried |
| 128, 16 and 32 match positions | all; positions found | stack buffer / rented array | guessed | none | cd6004e, 312f2fe | ok |
| `StackMatches` = 16 | .NET Framework; matches | stack buffer / rented array | guessed | none for the value | c282cda | ok |
| `ShortReplaceCopy` = 32 | .NET Framework; characters in a piece of the text; 32 is short | loop, four at a time / `Buffer.MemoryCopy` | swept, every 4 | ten pieces: 20 285/306, 28 273/331, 40 319/346, 48 389/390; in the finished build level at 32 and 40 | measured at ac32a6c; split from the next row | ok |
| `ShortNewValueCopy` = 16 | .NET Framework; characters in the new value; 16 is short | loop, one at a time / `Buffer.MemoryCopy` | swept, every 4 | ten matches: 12 232/244, 16 252/246, 20 270/259 | measured at ac32a6c; was `ShortReplaceCopy` | ok |
| `LongFirstMatch` = 112 | .NET Framework; view length, one-character old value; 112 is long | `FindPinned` / `IndexOfPinned` for the first match | swept, every 16 | no match: 64 23.6/31.1, 96 30.3/33.9, 112 33.6/33.7, 128 37.0/35.3 | measured at ac32a6c, alone | ok |
| `LongReplaceChar` = 1200 | .NET Framework; view length, one-character old value; 1200 is short | `ReplaceStringFrom` / `ReplaceCharLong` | coarse, every 100 to 200 | a match every 100: 900 752/767, 1000 870/789; every 50: 1000 1083/1114, 1200 1332/1285; every 6: 1200 5218/5307 | measured at 5b00f86 with the new sample; `RareMatches` added with it | ok. Anything from 1000 to 1200 is within the noise |
| `RareMatches` = 3, in `MatchSample` = 128 | .NET Framework; matches in the 128 characters from the first one on, in text past `LongReplaceChar`; 3 is rare | `ReplaceChar` over spans / `ReplaceStringFrom` | coarse: a match every 20 to 60 characters | 2000 characters (spans / pinned): every 40 2590/2470, 45 2406/2411, 60 2075/2330 | measured at 5b00f86; `LongReplaceChar` moved with it | ok. Judged by the start of the text only |
| `ShortLine` = 32 in `ReplaceLineEndings` | .NET 8 and 9; characters to search; 32 is short | `IndexOfLineEnding` / `IndexOfAny` | swept, every 8 to 32 | no line ending 32 12.5/14.2, 64 14.1/16.1, 96 18.1/17.9; `\n` at the end 16 71/64, 32 73/68, 64 87/74 | measured at ac32a6c, alone | ok. A compromise: text without a line ending would gain up to 96, text that ends in one loses 5 to 8 at any length |

## Split

On .NET Framework, `Split` is a chain: at one character without options, two loops, then `SplitCounted` from 48. With `RemoveEmptyEntries` it is
`FillPieces`, `SplitNonEmpty` from 48, and the array builder from 192, so a change to `SplitNonEmpty` touches both ends. With a count above 16 it is
`FillPieces`, then `SplitCounted` from 24. At white-space it is `FillPieces` at any length.

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortSeparatorScan` = 8, 10 | .NET 10+: 8; .NET 6 to 9: 10; characters left; the value is long | scalar loop / `IndexOf` | swept, as stand-alone methods, without a separator | .NET 10: 7 6.4/7.2, 8 6.9/5.2; .NET 8: 9 6.9/7.2, 10 7.4/7.2 | 3546e0d | ok, .NET 6 not measured |
| `PinnedSeparatorScan` = 128 | .NET Framework; characters left; 128 is short | `FindPinned` / 128 that way, then `IndexOf` | one character: tried 16 to 128; a string: tried 32, 64, 96, 128, 256 | one character, pieces of 60 in 2000: 64 1520, 112 1322, 128 1294. `", "` (64 / 128 / 256): a comma every 60 characters, 128 116/90/91, 400 258/247/230; no comma, 200 100/108/90, 2000 197/209/236 | c7bd2b7; the string measured at ac32a6c, alone | ok. 256 gains up to 10% with commas from 200 to 400 characters, and loses up to 25% without them in longer text. One reading of 1.6 times at 128 didn't repeat |
| `PinnedSeparatorDense` = 64 | .NET Framework; distance to a false hit; 64 is far | span search for the whole separator / back to the loop | guessed | none near 64 | 80b03ac | ok |
| `PinnedSeparatorRest` = 256 | .NET Framework; positions left after a false hit; 256 is short | back to the loop / span search for the whole separator | coarse: 64 to 2000; 600 tried | whole text one way, a false hit every 20 characters: 256 226/249, 512 442/459, 1024 976/914 | measured at ac32a6c, alone | ok. A build with 600 read the same up to 1024 |
| `PinnedAnyScan` = 64 | .NET Framework; characters left, two or three separators; also `IndexOfAny`, `LastIndexOfAny`; 64 is short | `FindPinned`, `FindLastPinned` / 64 that way, then a span search | tried: 32, 64, and 128 with an earlier loop | none, 64 characters: 141 with 32, 126 with 64 | c7bd2b7, reused by fd52d8d | ok for `EnumerateSplit`; no other value compared for the other two |
| `CharNoSeparatorCheck` = 16 | .NET 8+; view length; 16 is long | `IndexOf` first / array builder directly | bracketed: 8, 32, 256 | 8, no separator: .NET 8 11-12 against 26 | 95c4271 | ok. Short text with a separator, which pays for the check, was not measured |
| `AnyCharNoSeparatorCheck` = 16 | as above, `Split(char[])` | `IndexOfAny` first / array builder directly | structural: where the vectors of `CollectAnyChar` start | 8, no separator: .NET 8 18-21 against 52-57 | cfc8a41 | ok, as above |
| `StringNoSeparatorCheck` = 16 | as above, `Split(Stringlet)` | `IndexOf` first / array builder directly | bracketed: 8, 32, 256; value reused | 8, no separator: .NET 8 24 against 41-44 | c3f041f | ok, as above |
| `PinnedSplit` = 72, `Split(string, RemoveEmptyEntries)` | .NET Framework; view length; 72 is long | `SplitNonEmptyText` / array builder | swept without the separator and with pieces of 60; coarse for the rest | not there: 72 146/149, 74 150/149, 96 181/156; pieces of 6: 96 378/510, 256 1021/1117 | measured at f88d8ea | ok. Text without the separator decides; words would gain past 256 |
| `CountedSplitCount` = 24 | .NET Framework; view length, one to three characters, a count above 16, no options; 24 is long | `FillPieces` / `SplitCounted` | swept, every 4 | one character (`FillPieces` / counted): pieces of 6 8 63/51, 24 142/102; of 20 20 57/64, 24 76/75, 28 97/85; not there 24 57/62, 32 61/59. Two: not there 16 66/54 | measured at ac32a6c; replaces `PinnedSplit`, `PinnedSplitAny` and `PinnedSplitCount` for these calls | ok. One character that isn't there pays 5 up to 31 |
| `PinnedSplitText` = 86 | .NET Framework; view length, a string that `SplitCountedPair` doesn't take; 86 is long | `SplitPinned` / array builder | swept | ",", pieces of 20: 84 262/265, 86 273/267, 96 306/291; of 60: 88 168/186, 94 226/201 | measured at f88d8ea | ok. Words cross between 160 and 192, text without the separator past 256 |
| `PinnedSplitCount` = 56 | .NET Framework; view length, one character, `RemoveEmptyEntries` with a count above 16; 56 is long | `FillPieces` / array builder | swept, every 8 | pieces of 6: 48 257/267, 56 314/298; of 20 56 173/186, 64 200/196; of 2 48 422/442, 56 517/509; not there 40 104/104 | measured at ac32a6c, with `CountedSplitCount` | ok |
| `CountedSplit` = 48 | .NET Framework; view length, one character; 48 is long | `SplitPinned` / `SplitCounted` | coarse, every 8 | pieces of 12 then none (loops / counted): 40 105/112, 42/53; 48 127/124, 47/51 | 6505a78 | ok |
| `CountedSplitAny` = 40 | .NET Framework; view length, one to three characters in an array, or a pair; 40 is long | `SplitPinned` / `SplitCounted`, `SplitCountedPair` | coarse, every 2 to 4 | one character (loops / counted): pieces of 60 38 59/63, 40 77/70; of 6 24 114/101; not there 40 57/62, 48 63/58 | 6505a78, swept again at 5b00f86, alone | ok. Pieces of 60 decide; text without the separator pays 5 ns up to 47. The pair was not swept again |
| `NonEmptySplit` = 48 | .NET Framework; view length, one character, `RemoveEmptyEntries`; 48 is long | `FillPieces` / `SplitNonEmpty` | coarse: 32, 48, 72 | pieces of 15 then none (old / new): 32 124/133, 75/95; 48 167/163, 104/101 | 8dc8b6b | ok |
| `NonEmptySplitEnd` = 192 | the same; 192 is long | `SplitNonEmpty` / array builder | bracketed: 128, 256, checked at 160 and 190 | pieces of 15 (builder / `SplitNonEmpty`): 128 319/291, 256 480/527. Pieces of 6 still win at 256 | 8dc8b6b | ok |
| `PinnedSplitAny` = 128 | .NET Framework; view length, two or three characters, `RemoveEmptyEntries` with a count above 16; 128 is long | `FillPieces` / array builder | coarse, every 8 to 64 | two characters: pieces of 6 96 598/646, 128 794/786; of 20 128 420/443, 192 595/571 | measured at ac32a6c, with `CountedSplitCount` | ok |
| `PinnedSplitFew` = 16 | .NET Framework; pieces asked for; 16 is few | `FillPieces` at any length / by the length | guessed: only 2 and 4 measured | 2 pieces of 2000 characters: 35 against 4513 | b83b7f8 | ok |
| `PinnedSplitScan` = 32 | .NET Framework; characters left in `NextSeparator`; 32 is short | loop / 32 that way, then `IndexOf` | guessed | none for the value | b83b7f8 | ok. The same kind of scan in `EnumerateSplit` ended at 128 and 64 |
| `SplitSearchLength` = 8 | .NET Framework; average piece; 8 is short | one loop / `IndexOf` for each piece | coarse: 4 to 30 | (loop / search), 256: pieces of 6 655/670, of 8 604/547 | 6505a78 | ok for `SplitCounted`; reused in `SplitNonEmpty` (8dc8b6b) without a sweep |
| `PairSearchLength` = 16 | .NET Framework; average piece; 16 is short | one loop / `IndexOf` for each piece | tried: 1, 8, 16 | 256, pieces of 10: 603 with 8, 406 with 16 | 6505a78 | ok. 16 was the largest tried |
| `SeveralStringsStack` = 64 | .NET 8+; separators | stack buffer / rented array | guessed | none | fbc1512 | ok |
| `SplitArray.StackPositions` = 128 | all; separators | stack buffer / rented array | guessed | none | 1cbd6be | ok |
| `Vector256`, `Vector128` in `SplitArray` | .NET 8+; view length; 16 (8 without 256-bit vectors) is long | scalar loop or `IndexOfAny` / vectors | structural | `CollectAnyChar` at 8, .NET 10: 30.2, scalar loop 34.2 | 1cbd6be, 312f2fe, bf6fe2d | ok |

## Search

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `CharSearchCutoff` = 40 | .NET Framework; view length; 40 is long | string's `IndexOf`, `LastIndexOf` / span search | bracketed: 8, 32, 256, checked later around 40 | (span / string side) `IndexOf` 39 23/26; `LastIndexOf` 39 31/28 | 2647ebf | ok. Slightly high for `IndexOf`, right for `LastIndexOf` |
| `SpanSearchesAnyFaster`, 16 and 3 | .NET Framework without `STRINGLET_UNSAFE`; view length, characters sought | string's `IndexOfAny` / span search | coarse, every 4 | 2 characters (span / string): 12 20/21, 16 22/25; 4 characters at 16 45/29 | 2647ebf, 5e322e5 | ok |
| `SpanSearchesLastAnyFaster`, 8 and 32 | .NET Framework; view length: from 9 for up to 3 characters, from 32 for 4 or 5 | string's `LastIndexOfAny` / span search | coarse, every 4 | (span / string) 2 characters: 4 16/16, 8 17/22; 5 characters: 32 74/75 | 5e322e5 | ok. The span search already won at 8. With `STRINGLET_UNSAFE` only the 32 is used |
| `ShortIgnoreCase` = 7, 8 in `TextSearch.IndexOfIgnoreCase` | .NET 10+: 7; .NET 8 and 9: 8; text length less value length; the value is long | `ShortIndexOfIgnoreCase` / the runtime's search | swept; the runtime's vectors start at 8 positions, a difference of 7 | a difference of 7, values of 2, 3 and 5 (loop / runtime): .NET 10 9.3/4.2, 8.6/5.3, 8.8/4.8; .NET 8 8.9/10.1, 8.3/10.0, 9.0/10.5 | measured at ac32a6c; .NET 10's `ShortIgnoreCaseSearch` replaced by it | ok. On .NET 8 the loop still wins by 1 to 2 up to a difference of 9, but loses as much when the first letter is common |
| `MissCost` = 6 | .NET 6+; positions skipped before a failed comparison | not a switch by itself, feeds `MissCredit` | guessed | none | 27399db | ok |
| `MissCredit` = 12 | .NET 6+; allowance; below 0 is past it | `LastIndexOfAny` for the first character / the runtime's search | tried: 24, 12 | .NET 8, 32 characters (24 / 12): dense 196/182, a hit at every fourth 90/121 | 27399db | ok |
| `PinnedIgnoreCaseLimit` = 128 | .NET Framework; positions in a row without the value's first ASCII character; 128 is long | pinned scan / `IndexOf`, `IndexOfAny` | coarse: 64, 128, 256 | 400 characters (64 / 128 / 256): a letter at every tenth or so 430/396/384, not there 412/413/431; 200, not there 101/104/103 | measured at ac32a6c; now counted from the last hit | ok |
| `PinnedIgnoreCaseScan` = 16 | the same, a character without case, text with more than 128 positions | pinned scan / `IndexOf` | tried: 16, 256 | 200, not there: 46 with 16, 103 scanned | measured at ac32a6c, with the row above | ok, other values not tried |
| `LastIndexOfScan` = 30 | .NET Framework; view length; 30 is long | `LastIndexOfShort` / span `LastIndexOf` | swept without a match and with one at the start; coarse for the rest | not there: 28 34/38, 36 39/40, in another build of the same loop 28 40/38, 36 48/40; match at the end 13/32 at any length | measured at f88d8ea | ok. No match crosses from 25 to 37 with the placement of the loop; a match near the end wins at every length |

## Between

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortDelimiterSearch` = 12, 16 | .NET 10+: 12; .NET 8 and 9: 16; characters left; the value is long | `ShortIndexOf` / span `IndexOf` | swept | .NET 10: 11 7.8/8.4, 12 9.7/8.4; .NET 8: 15 9.0/9.7, 16 10.8/9.8 | a855199 | ok, for a two-character delimiter that isn't there |
| `ShortIgnoreCaseSearch` = 20 | .NET 8 and 9; characters left; 20 is long | `ShortIndexOfIgnoreCase` / the runtime's search | swept, every 1 to 4 | delimiter of 5, not there: 16 18.3/16.7, 20 21.0/17.5; the rule of `TextSearch` instead: 14 20.8 against 16.8, but a delimiter of 2 at 18 18.3 against 21.7 | measured at ac32a6c; .NET 10 uses `ShortIgnoreCase` | ok. Long delimiters cross at 12, short ones above 20 |
| `PinnedBetween` = 24 | .NET Framework; view length in `Between` (24 is long); length of the piece before in `EnumerateBetween` (24 is short) | one loop / span `IndexOf` | bracketed: 8, 32; gaps of 20 and 30 | `EnumerateBetween` (always loop / this rule): gap 20 900/910, gap 30 1351/749 | be6e057 | ok |
| `DelimiterScan` = 24 | .NET Framework; characters after the position; 24 is short | loop / 24 that way, then `IndexOfPinned` | tried, as one of four designs | `EnumerateBetween` at 256: 726, the others 875-1083 | be6e057 | ok |

## Comparison and hashing

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `EqualityCutoff` = 12 | .NET Framework; length, in the dictionary and the pool; 12 is long | loop over the indexer / span `SequenceEqual` | coarse: 0, 8, 12, 16, 24, 32, never | whole benchmark, µs, lines and words: 8 243, 413; 12 241, 403; 16 245, 408 | 57a2508 | ok. `EqualsPinned` (50707a9), newer, was not tried here |
| `CompareCutoff` = 48 | .NET Framework without `STRINGLET_UNSAFE`; length; 48 is long | `string.CompareOrdinal` / span `SequenceEqual` | swept, every 8 to 32 | equal: 24 19.9/20.7, 32 23.8/20.5, 48 36.2/21.2, 128 76/25; first character differs: 7.1/20.6 at any length | measured at ac32a6c, alone | ok. A compromise between equal text, which crosses at 26, and text that differs at once, which never does |
| `CommonIgnoringCase.MinLength` = 8 | .NET 8+; shorter length; 8 is long | loop / vectors over the common part, then the loop | structural | .NET 8 (before / after), last differs: 8 16.3/22.3, 20 35.6/21.2 | 5d7988e | ok. A higher limit was not tried |
| `ShortCompareLimit` = 32 | .NET 10+; shorter length; 32 is short | `CompareOrdinalShort` / `SequenceCompareTo` | swept | (four at a time / span) 32 6.6/10.0, 33 6.7/6.1 | f2007b9 | ok |
| `PinnedCompare` = 257 | .NET Framework; shorter length; 257 is long | eight at a time / `SequenceCompareTo` | coarse: 224, 256, 320 | 256 34/42, 320 48/45 | 6ef27e5 | ok |
| `PinnedEquals` = 289 | .NET Framework; length; 289 is long | eight at a time / `SequenceEqual` | coarse: 256, 272, 288, 320 | 288 28/33, 320 39/34 | 50707a9 | ok |
| `PairsAsked` = 4 | .NET Framework; equal pairs outside ASCII, ignoring case | in place / `string.Compare` for the rest | tried: never, 8, 4 | Greek, 256: 1427, 865, 841 | 633da13 | ok |
| `LongRest` = 24 | .NET Framework; characters left at the fourth pair; 24 is short | in place / `string.Compare` for the rest | tried: 8, 24 | (8 / 24) accented 32 129/120, Greek 16 115/123 | 633da13 | ok |
| `PinnedHash` = 5 | .NET Framework; length; 5 is long | `Legacy64` / `Legacy64Pinned` | bracketed: 4, 8 | (indexer / pinned) 4 7/7, 8 9/8 | bacf98d | ok |

## Lines

The chain in `GetLinePosition` and `GetLineIndex`: scalar loop, then `Contains` and `Count`, and with a `\r` in the text a loop over `IndexOfAny`.
All were measured with `\n` only.

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortLineIndexPrefix` = 8 | .NET 10+; characters before the view; 8 is long | `ShortLineIndex` / vectors | swept | scalar/vector: 7 5.7/7.9-8.7, 8 6.5/5.1-5.6 | d8d3617 | ok |
| `ShortLinePositionPrefix` = 15 | .NET 10+; the same; 15 is long | `ShortLinePosition` / vectors | swept | 14 10.8/11.0, 15 11.1/8.0; at 17 to 19 scalar is up to 1 faster again | d8d3617 | ok |
| `ShortLineIndexPrefix` = 25 | .NET 8 and 9; the same; 25 is long | as above | swept | 24 13.0-13.6/14.6-15.5, 25 13.5-13.9/12.3 | d8d3617 | ok |
| `ShortLinePositionPrefix` = 41 | .NET 8 and 9; the same; 41 is long | as above | swept | 40 20.7-21.4/23.4-23.5, 41 21.2-21.4/21.0 | d8d3617 | ok |
| `ShortLineIndexPrefix` = 12, `ShortLinePositionPrefix` = 6 | other targets; the same; the value is long | scalar loop / `IndexOfAny` | swept on .NET Framework, every 2 | index: 10 18.7/19.0, 12 20.5/19.3, 16 31.5/21.3; position: 4 15.5/15.4, 6 19.2/15.8 | measured at ac32a6c, together | ok. .NET 6 not swept. Not used on .NET Framework with `STRINGLET_UNSAFE`, which always runs the loop |
| `LineBlockBuffer.ShortLine` = 20 | .NET Framework; length of the previous line, and characters read one by one; 20 is short | loop / `IndexOfTerminator` | swept, every 4, then 12, 16 and 20 compared | per line, one way always: 16 24.4/26.0, 20 33.7/26.9; finished (20 / 16 / 12): lines of 14 19.5/19.6/24.6, 18 21.8/26.6/26.6, mixed around 10 24/30/34 | measured at ac32a6c, alone | ok |

## Trim and white space

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `TrimLoopCharacters` = 10 | .NET Framework; characters in the set; 10 is short | `IsOneOf` / span `IndexOf` | tried: none, 20, 10 | set of 10, 20 to trim: 224 against 371; set of 20: two runs disagree | 71bc998 | ok, 11 to 19 not measured |
| `TrimLoopCharacters` = 12 | .NET 8+; the same; 12 is short | `IsOneOf` / span `IndexOf` | swept, every 1 to 2 | nothing to trim: .NET 10 10 8.5/9.9, 12 9.9/9.9, 14 10.9/9.9, .NET 8 12 10.4/12.6, 16 12.8/12.6; 20 to trim at 12: 261/354, 276/408 | measured at ac32a6c, alone | ok. .NET 8 by itself would be 14 |
| `ShortWhiteSpace` = 8 | .NET 8+; view length; 8 is short | every character tested / the first tested, then `IndexOfAnyExcept` | swept, every 1 to 2 | all white space: .NET 10 6 4.8/6.9, 8 7.0/6.3; .NET 8 8 6.5/7.3, 10 7.5/7.3 | measured at ac32a6c, alone | ok. .NET 8 crosses at 10, by less than 1 |

## UTF-8, builders, parsing, pool

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `Utf8Window` = 256 | all; characters gathered before the encoder is called; on .NET 8+ also the length of a piece that is encoded in place | gathered in a window / encoded in place | tried: 32, 64, 96, 128, 512, 1024 | 4000 characters, .NET 10 (64 / 256): pieces of 100 971/1293, of 40 2327/1877 | measured at ac32a6c, with the next row | ok. No other value is better for every length of piece |
| `Utf8InPlace` = 33 | .NET Framework; length of a builder piece; 33 is long, all that is referenced | gathered in the window / encoded in place | tried: 33, 48, 96, 160 | 4000 characters: pieces of 40 2783/4911 (48), of 60 2496/4209 (96); with ", " between, of 100 4129/5163 (160) | measured at ac32a6c, with the encoder from pinned text | ok. Follows `CopyThreshold`. On .NET 8 the same rule cost up to 60% with short pieces between |
| `StackWhiteSpaceLimit` = 256 | all; length of a GUID in "X" format; 256 is short | stack buffer / rented array | guessed | none | f4a3460 | ok |
| `StringletBuilder.CopyThreshold` = 32 | all; length of the appended piece; 32 is short | copied / referenced | swept, every 8 to 32 | 100 pieces (copied / referenced): .NET 10 32 1102/1094, 48 1310/1230; .NET 8 32 1166/1181, 48 1435/1280; .NET Framework 64 4716/5200, 128 5677/5658; 4 pieces, .NET 10: 16 102/42, 64 120/63 | measured at ac32a6c, alone | ok. .NET Framework would gain up to 100 with many pieces, and lose with few |
| `MinChunkSize` = 16, `MaxChunkSize` = 8000 | all; size of a chunk | limits, not a choice of algorithm | structural, as `StringBuilder` | none | 81dd591 | ok |
| `WriteWindow` = 256 | all; length of a referenced segment that is written to; 256 is short | the segment is copied / a window around the write is | guessed | none | 81dd591 | ok |
| `StringletPool.DefaultCapacity` = 16, three quarters full | all; entries | table growth, not a choice of algorithm | guessed | none | 6038f0d | ok |
