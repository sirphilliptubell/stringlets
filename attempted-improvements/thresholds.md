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
| `ShortJoinCopy` = 16 | .NET Framework; characters in one part; 16 is short | loop, four at a time / `Buffer.MemoryCopy` | tried: never, 16, always | 50 parts (always `MemoryCopy` / 16 / always loop): of 16 588/433/438, of 24 609/617/506, of 40 575/565/703 | 24f4327 | **doubtful**: with 50 parts the crossover is between 24 and 40 |
| separator of 1 or 2 in `Join` | all; separator length | direct stores / a copy | guessed, as the usual separators | ", " .NET 8 at 8: 36 against 46 | 24f4327, 129e4d7 | ok, 3 and more not tried |
| `LongFormat` = 64 | .NET 8+; length of the format; 64 is long | `string.Format` on a copy / `FormatPlain` | bracketed: 32, 256 | .NET 10 (`FormatPlain` / `string.Format`): 32 57-59/51-57, 256 108-122/149-164 | ac4774f | ok. Depends on the arguments: a string argument gained at short lengths too |
| `MaxFormatItems` = 16 | .NET 8+; items in the format; 16 is few | `FormatPlain` / `string.Format` | guessed: size of a stack buffer | none | ac4774f | ok |

## Normalize

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `WideAsciiFrom` = 32 | .NET Framework; view length; 32 is long | 8 characters at a time / 16 at a time | coarse: limits 16, 32, 48, 64 at every 8 characters | at 32 to 40: 7.1-7.5 with 32, 8.0-8.5 with 48 | 4e95744 | ok, ASCII words only |
| `FormC.Copy`, 32 | .NET Framework; characters to copy; 32 is long | loop, four at a time / `Buffer.MemoryCopy` | guessed | none | 0406042 | **doubtful**: `PinnedCopy` measured the same two and 32 lost to 15 |
| `FormC.IndexOfNotBelow`, 32 | .NET Framework; characters left; 32 is long | 4 at a time / 16 at a time while ASCII | guessed; only the wide step itself was measured | mark at the end of 256: 103 with the step, 179 without. Text full of marks, 256: 1801 with, 1522 without (separate runs) | 0406042 | **doubtful**: 14-19% slower on long text with many marks |

## Replace

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortReplacePrefix` = 64 | .NET 8+; index of the first match; 64 is short | one pass over everything / copy the start, then replace the rest | bracketed: compared only up to index 62 | match at 62: .NET 8 30.1 against 35.1, .NET 10 28.6 against 29.4 | 9145014 | **doubtful**: one pass still won at the highest index measured |
| `ShortReplaceChar` = 12 | .NET 8+; view length; 12 is short | `ReplaceCharShort` / `ReplaceChar` | coarse: 8, 12, 16, 20 | .NET 10, one match, new value of two (loop / other): 12 52/63, 16 61/60, 20 73/63 | bee8daf | ok. With many matches the loop won up to 32 |
| `ShortReplacement` = 2 | .NET 8+; length of the new value | as above, both must hold | bracketed: 0, 2, 10 | new value of ten, half matching at 8, .NET 10: loop 129, other 110 | bee8daf | ok, 3 to 9 not measured |
| new value of 1 or 2 | all; length of the new value; also `ReplaceLineEndings` | direct stores / a copy for each match | bracketed: 1 and 2 against a copy | 256, " " to ", ": .NET 8 346-356 against 490-498 | a47649e, 019702c | ok, 3 and more not tried |
| 128, 16 and 32 match positions | all; positions found | stack buffer / rented array | guessed | none | cd6004e, 312f2fe | ok |
| `StackMatches` = 16 | .NET Framework; matches | stack buffer / rented array | guessed | none for the value | c282cda | ok |
| `ShortReplaceCopy` = 16 | .NET Framework; characters to copy; 16 is short | loop / `Buffer.MemoryCopy` | guessed; same value as `ShortJoinCopy` | none for `Replace` | c282cda | **doubtful**, as `ShortJoinCopy` |
| `LongFirstMatch` = 64 | .NET Framework; view length, one-character old value; 64 is long | `FindPinned` / `IndexOfPinned` for the first match | bracketed: 63, 64 with one algorithm each | no match: `FindPinned` at 63 34, `IndexOf` at 64 43 | c282cda | **doubtful**: the crossover is above 64 |
| `LongReplaceChar` = 1200 | .NET Framework; view length, one-character old value; 1200 is short | `ReplaceStringFrom` / `ReplaceCharLong` | coarse, every 100 to 200 | a match every 100: 900 752/767, 1000 870/789; every 50: 1000 1083/1114, 1200 1332/1285; every 6: 1200 5218/5307 | measured at 5b00f86 with the new sample; `RareMatches` added with it | ok. Anything from 1000 to 1200 is within the noise |
| `RareMatches` = 3, in `MatchSample` = 128 | .NET Framework; matches in the 128 characters from the first one on, in text past `LongReplaceChar`; 3 is rare | `ReplaceChar` over spans / `ReplaceStringFrom` | coarse: a match every 20 to 60 characters | 2000 characters (spans / pinned): every 40 2590/2470, 45 2406/2411, 60 2075/2330 | measured at 5b00f86; `LongReplaceChar` moved with it | ok. Judged by the start of the text only |
| `ShortLine` = 32 in `ReplaceLineEndings` | .NET 8 and 9; characters to search; 32 is short | `IndexOfLineEnding` / `IndexOfAny` | bracketed: comparisons never run past 32 | at 32 (comparisons / `IndexOfAny`): no line ending 12.8/18.5, `\n` at the end 80/74 | f066737 | **doubtful**: too low without a line ending, too high with one at the end |

## Split

On .NET Framework, `Split` is a chain: at one character without options, two loops, then `SplitCounted` from 48. With `RemoveEmptyEntries` it is
`FillPieces`, `SplitNonEmpty` from 48, and the array builder from 192, so a change to `SplitNonEmpty` touches both ends.

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortSeparatorScan` = 8, 10 | .NET 10+: 8; .NET 6 to 9: 10; characters left; the value is long | scalar loop / `IndexOf` | swept, as stand-alone methods, without a separator | .NET 10: 7 6.4/7.2, 8 6.9/5.2; .NET 8: 9 6.9/7.2, 10 7.4/7.2 | 3546e0d | ok, .NET 6 not measured |
| `PinnedSeparatorScan` = 128 | .NET Framework; characters left; 128 is short | `FindPinned` / 128 that way, then `IndexOf` | tried: 16 to 128 | pieces of 60 in 2000: 64 1520, 112 1322, 128 1294 | c7bd2b7 | ok for one character, though 128 was the largest tried. **Stale** for a string (80b03ac), where the value was only reused |
| `PinnedSeparatorDense` = 64 | .NET Framework; distance to a false hit; 64 is far | span search for the whole separator / back to the loop | guessed | none near 64 | 80b03ac | ok |
| `PinnedSeparatorRest` = 256 | .NET Framework; positions left after a false hit; 256 is short | back to the loop / span search for the whole separator | bracketed: 256, 500, 2000 | false hits every 33, 500 characters: 264 against 236 before | 80b03ac | **doubtful**: probably too low, text of 500 is slower with the span search |
| `PinnedAnyScan` = 64 | .NET Framework; characters left, two or three separators; also `IndexOfAny`, `LastIndexOfAny`; 64 is short | `FindPinned`, `FindLastPinned` / 64 that way, then a span search | tried: 32, 64, and 128 with an earlier loop | none, 64 characters: 141 with 32, 126 with 64 | c7bd2b7, reused by fd52d8d | ok for `EnumerateSplit`; no other value compared for the other two |
| `CharNoSeparatorCheck` = 16 | .NET 8+; view length; 16 is long | `IndexOf` first / array builder directly | bracketed: 8, 32, 256 | 8, no separator: .NET 8 11-12 against 26 | 95c4271 | ok. Short text with a separator, which pays for the check, was not measured |
| `AnyCharNoSeparatorCheck` = 16 | as above, `Split(char[])` | `IndexOfAny` first / array builder directly | structural: where the vectors of `CollectAnyChar` start | 8, no separator: .NET 8 18-21 against 52-57 | cfc8a41 | ok, as above |
| `StringNoSeparatorCheck` = 16 | as above, `Split(Stringlet)` | `IndexOf` first / array builder directly | bracketed: 8, 32, 256; value reused | 8, no separator: .NET 8 24 against 41-44 | c3f041f | ok, as above |
| `PinnedSplit` = 72, `Split(string, RemoveEmptyEntries)` | .NET Framework; view length; 72 is long | `SplitNonEmptyText` / array builder | swept without the separator and with pieces of 60; coarse for the rest | not there: 72 146/149, 74 150/149, 96 181/156; pieces of 6: 96 378/510, 256 1021/1117 | measured at f88d8ea | ok. Text without the separator decides; words would gain past 256 |
| `PinnedSplit` = 72, one character in an array | .NET Framework; view length, a count above 16; 72 is long | `FillPieces` / the enumerable, then the array builder | coarse, every 2 to 8 | pieces of 2: 48 433/435, 72 682/588; of 6: 56 306/308, 72 377/351; not there 72 124/151 | measured at f88d8ea | **doubtful**: too high for short pieces |
| `PinnedSplitText` = 86 | .NET Framework; view length, a string that `SplitCountedPair` doesn't take; 86 is long | `SplitPinned` / array builder | swept | ",", pieces of 20: 84 262/265, 86 273/267, 96 306/291; of 60: 88 168/186, 94 226/201 | measured at f88d8ea | ok. Words cross between 160 and 192, text without the separator past 256 |
| `PinnedSplitCount` = 48 | .NET Framework; view length, one character, a count above 16; 48 is long | `FillPieces` / array builder | swept | pieces of 2: 40 370/364, 48 436/397; of 20: 48 158/164, 64 202/180; not there 32 72/103, 34 112/105 | measured at f88d8ea | ok. The kinds of text cross from 33 to 50; `NonEmptySplit` keeps it from going lower |
| `CountedSplit` = 48 | .NET Framework; view length, one character; 48 is long | `SplitPinned` / `SplitCounted` | coarse, every 8 | pieces of 12 then none (loops / counted): 40 105/112, 42/53; 48 127/124, 47/51 | 6505a78 | ok |
| `CountedSplitAny` = 40 | .NET Framework; view length, one to three characters in an array, or a pair; 40 is long | `SplitPinned` / `SplitCounted`, `SplitCountedPair` | coarse, every 2 to 4 | one character (loops / counted): pieces of 60 38 59/63, 40 77/70; of 6 24 114/101; not there 40 57/62, 48 63/58 | 6505a78, swept again at 5b00f86, alone | ok. Pieces of 60 decide; text without the separator pays 5 ns up to 47. The pair was not swept again |
| `NonEmptySplit` = 48 | .NET Framework; view length, one character, `RemoveEmptyEntries`; 48 is long | `FillPieces` / `SplitNonEmpty` | coarse: 32, 48, 72 | pieces of 15 then none (old / new): 32 124/133, 75/95; 48 167/163, 104/101 | 8dc8b6b | ok |
| `NonEmptySplitEnd` = 192 | the same; 192 is long | `SplitNonEmpty` / array builder | bracketed: 128, 256, checked at 160 and 190 | pieces of 15 (builder / `SplitNonEmpty`): 128 319/291, 256 480/527. Pieces of 6 still win at 256 | 8dc8b6b | ok |
| `PinnedSplitAny` = 128 | .NET Framework; view length, two or three characters, a count above 16; 128 is long | `FillPieces` / array builder | bracketed: 64, 128, 256 without a count | (builder / `FillPieces`) sparse: 128 309/296, 256 419/552; words 256 1747/1465 | b83b7f8 | **stale**: 8dc8b6b sends the measured case elsewhere, and a count above 16 was not compared |
| `PinnedSplitWhiteSpace` = 256 | .NET Framework; view length; 256 is long | `FillPieces` / array builder | bracketed: 128, 256, 512 | (builder / `FillPieces`) words: 256 1327/1362; sparse: 256 923/706, 512 1687/1348 | b83b7f8 | **doubtful**: too low for sparse text |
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
| 8 in `TextSearch.IndexOfIgnoreCase` | .NET 8+; text length less value length; 8 is long | `ShortIndexOfIgnoreCase` / the runtime's search | structural: the runtime's vectors start at 8 positions; checked at 6, 8, 10, 12 | .NET 8, value of three in text of 10 (runtime / loop): 14.0/17.5, dense 14.0/28.6 | 3e662c0 | **doubtful**: a difference of 7 is already 8 positions, so the loop runs one length too far for values of three |
| `MissCost` = 6 | .NET 6+; positions skipped before a failed comparison | not a switch by itself, feeds `MissCredit` | guessed | none | 27399db | ok |
| `MissCredit` = 12 | .NET 6+; allowance; below 0 is past it | `LastIndexOfAny` for the first character / the runtime's search | tried: 24, 12 | .NET 8, 32 characters (24 / 12): dense 196/182, a hit at every fourth 90/121 | 27399db | ok |
| `PinnedIgnoreCaseLimit` = 128 | .NET Framework; positions; 128 is short | pinned scan / 16 that way, then vectors | tried: one other design | new against before: 128 78/109, 256 145/144 | 25605b7 | **stale** (ae90a69), and the two sides were never compared at one length |
| `PinnedIgnoreCaseScan` = 16 | the same; first positions of long text | pinned scan / vectors | tried: 64, 16 | 256: 166 with 64, 145 with 16 | 25605b7 | **stale** (ae90a69) |
| `LastIndexOfScan` = 30 | .NET Framework; view length; 30 is long | `LastIndexOfShort` / span `LastIndexOf` | swept without a match and with one at the start; coarse for the rest | not there: 28 34/38, 36 39/40, in another build of the same loop 28 40/38, 36 48/40; match at the end 13/32 at any length | measured at f88d8ea | ok. No match crosses from 25 to 37 with the placement of the loop; a match near the end wins at every length |

## Between

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `ShortDelimiterSearch` = 12, 16 | .NET 10+: 12; .NET 8 and 9: 16; characters left; the value is long | `ShortIndexOf` / span `IndexOf` | swept | .NET 10: 11 7.8/8.4, 12 9.7/8.4; .NET 8: 15 9.0/9.7, 16 10.8/9.8 | a855199 | ok, for a two-character delimiter that isn't there |
| `ShortIgnoreCaseSearch` = 12, 20 | .NET 10+: 12; .NET 8 and 9: 20; the same | `ShortIndexOfIgnoreCase` / the runtime's search | coarse, steps of 2 to 4 | none (loop / runtime), .NET 8: 20 35.2/40.6, 24 45.1/40.6; .NET 10: 12 35.4/35.5 | 066d306 | **stale** (3e662c0 changed the loop). Same two algorithms as the 8 in `TextSearch`, with another limit |
| `PinnedBetween` = 24 | .NET Framework; view length in `Between` (24 is long); length of the piece before in `EnumerateBetween` (24 is short) | one loop / span `IndexOf` | bracketed: 8, 32; gaps of 20 and 30 | `EnumerateBetween` (always loop / this rule): gap 20 900/910, gap 30 1351/749 | be6e057 | ok |
| `DelimiterScan` = 24 | .NET Framework; characters after the position; 24 is short | loop / 24 that way, then `IndexOfPinned` | tried, as one of four designs | `EnumerateBetween` at 256: 726, the others 875-1083 | be6e057 | ok |

## Comparison and hashing

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `EqualityCutoff` = 12 | .NET Framework; length, in the dictionary and the pool; 12 is long | loop over the indexer / span `SequenceEqual` | coarse: 0, 8, 12, 16, 24, 32, never | whole benchmark, µs, lines and words: 8 243, 413; 12 241, 403; 16 245, 408 | 57a2508 | ok. `EqualsPinned` (50707a9), newer, was not tried here |
| `CompareCutoff` = 48 | .NET Framework without `STRINGLET_UNSAFE`; length; 48 is long | `string.CompareOrdinal` / span `SequenceEqual` | bracketed: 8, 32, 256 | `Equals`: 47 14, 48 20; first character differs 47 8, 48 19 | 2647ebf | **doubtful**: the member gets slower at the limit |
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
| both, 32 | other targets; the same; 32 is long | scalar loop / `IndexOfAny` | guessed: 8, 32 and 256 only | none | f17d847 | **stale** (8b72cfb, 748c088, 373f1a6). Not used on .NET Framework with `STRINGLET_UNSAFE`, which always runs the loop |
| `LineBlockBuffer.ShortLine` = 20 | .NET Framework; length of the previous line, and characters read one by one; 20 is short | loop / `IndexOfTerminator` | tried: 32, 16, 20 | per line (search only / 16 / 20): 16 38.5/41.9/36.2, 24 41.8/45.6/46.7 | e1ae1fb | **stale** (e366868) |

## Trim and white space

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `TrimLoopCharacters` = 10 | .NET Framework; characters in the set; 10 is short | `IsOneOf` / span `IndexOf` | tried: none, 20, 10 | set of 10, 20 to trim: 224 against 371; set of 20: two runs disagree | 71bc998 | ok, 11 to 19 not measured |
| `TrimLoopCharacters` = 6 | .NET 8+; the same; 6 is short | `IsOneOf` / span `IndexOf` | tried: 10, 6 | set of 10 (loop / search), nothing to trim then 20: .NET 10 17.4/14.0, 103/197; .NET 8 15.4/17.0, 102/278 | d69fcc2 | **doubtful** on .NET 8: chosen from .NET 10, while the loop still won at 10 there |
| `ShortWhiteSpace` = 8 | .NET 8+; view length; 8 is short | every character tested / the first tested, then `IndexOfAnyExcept` | tried: 12, 8 | .NET 8 at 10 spaces: 10.5 with limit 12, 13.0 with limit 8 | 31e0447 | **stale** (0f7ff70), and the .NET 8 crossover looks higher than 8 |

## UTF-8, builders, parsing, pool

| Constant | Runtimes, what it counts | Up to it / past it | Chosen | Evidence | Set by | State |
|---|---|---|---|---|---|---|
| `MinPinnedSpan` = 48 | .NET Framework; source characters; 48 is long | `Encode` / `EncodePinned` | coarse: 16, 32, 40, 48, 56, 64 | accented (span / pinned): 40 195/191, 48 216/204; ASCII 32 165/129 | a4ffda5 | **stale** (e597b1d made `EncodePinned` faster for ASCII) |
| `Utf8Window` = 256 | all; length of a builder piece; 256 is long | gathered in a window / encoded in place | guessed | none for the size | 00ed873 | **stale** (31e4d3c, f6d903f, a4ffda5, e597b1d) |
| `StackWhiteSpaceLimit` = 256 | all; length of a GUID in "X" format; 256 is short | stack buffer / rented array | guessed | none | f4a3460 | ok |
| `StringletBuilder.CopyThreshold` = 32 | all; length of the appended piece; 32 is short | copied / referenced | bracketed: 32, 48, 64, 128, .NET 10 only | 100 pieces, µs (copied / referenced): 48 1.52/1.46, 64 1.76/1.59 | 81dd591 | **doubtful**: pieces of 32 are copied, so the benchmark at 32 compared copying with itself |
| `MinChunkSize` = 16, `MaxChunkSize` = 8000 | all; size of a chunk | limits, not a choice of algorithm | structural, as `StringBuilder` | none | 81dd591 | ok |
| `WriteWindow` = 256 | all; length of a referenced segment that is written to; 256 is short | the segment is copied / a window around the write is | guessed | none | 81dd591 | ok |
| `StringletPool.DefaultCapacity` = 16, three quarters full | all; entries | table growth, not a choice of algorithm | guessed | none | 6038f0d | ok |
