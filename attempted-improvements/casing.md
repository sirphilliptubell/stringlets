# Casing

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## Culture and invariant ToUpper/ToLower (items 11 to 14; the NonAscii variants, items 16, 23, 29, 37)

**Goal:** about 1.5-1.75x at every length for ASCII text. The conversion went through a scratch buffer: convert,
compare with the source, then copy into a new string. Three passes, plus zeroing a 256-character stack buffer
(the library has no `SkipLocalsInit`).

**Kept:** on .NET 8+, ASCII text (`Ascii.IsValid`) changes exactly when it holds a letter of the other case, in every
culture. The Turkish mappings of `I` and `i` are within those ranges, so the check stays exact. So test that
(`ContainsAnyInRange`), and convert straight into the result string when it holds one. Quick runs against the
committed code in the same session: `ToLowerInvariant` 1.73/1.54/1.40x → 1.33/1.17/1.16x, `ToUpper` 1.56/1.66/1.53x →
1.21/1.18/1.17x (8/32/256). Non-ASCII text keeps the buffer path, within a few ns of before (the extra `IsValid`
scan). A test generator of ASCII text with `I`/`i` now runs against Invariant, en-US, tr-TR and el-GR.

**Tried, not kept** (all quick runs, compared with the committed code in the same session):
1. *A stack buffer sized to the view* (`stackalloc char[_length]` instead of 256): faster at 8 and 32 (1.73x → 1.37x),
   but together with the ASCII path the non-ASCII cases at 256 lost 30-50 ns. A variable-size `stackalloc` seems to be
   zeroed more slowly than a constant one.
2. *Two constant sizes* (32, else 256): did not remove the non-ASCII loss at 256.
3. *Non-ASCII text whose ASCII start holds a letter of the other case converted directly too* (it certainly changes,
   so the buffer's comparison isn't needed): better at 8, worse at 32 and 256 in two alternating runs (e.g.
   `ToUpperInvariant` NonAscii at 256: 1.40-1.74x against 1.16-1.20x). The two extra scans cost more than the copy saves.
4. *The buffer path moved into its own method*, so the ASCII path's frame carries no stack buffer or `finally`:
   unexpectedly made the ASCII path slower (34 ns against 24 at 8 characters, reproduced). Not understood; the
   version kept has both paths in one method.

## ToUpperOrdinal / ToLowerOrdinal (items 17, 19, 43)

**Goal:** 1.5x at 8 characters, 1.25-1.35x at 32 (against `ToUpperInvariant`/`ToLowerInvariant`).

**Tried, not kept:** the ASCII path from the culture casing above, with `Ascii.ToUpper`/`Ascii.ToLower` writing
straight into the result (`Ascii.IsValid`, then `ContainsAnyInRange`). Worse in almost every case against the
committed code in the same session: `ToLowerOrdinal` 1.48/1.50/1.33x against 1.33/1.30/0.98x, `ToUpperOrdinal` NonAscii
at 8: 1.19x against 0.88x. The current scan to the first change followed by `OrdinalCasing.Change` is already cheaper
than two vectorized passes plus `Ascii`'s conversion. In the same-session baseline the ordinal members are closer to
string than the stored run says (1.33-1.39x at 8, 0.98-1.16x at 256): the remaining gap is a few ns of fixed cost.

## ToString(Casing) (item 28)

**Tried, not kept:** the ASCII path of items 11-14 for the culture-based casings: 1.19/1.02/0.53x against
1.24/0.95/0.51x for the committed code in the same session, within noise. The string side here is `Substring` plus
`ToUpperInvariant`, two allocations, and in this session's baseline the gap was a few ns at 8 only.

## Culture casing of non-ASCII text on .NET 8 (regression from items 11-14)

**Kept:** check for an ASCII letter of the other case first. If there is one, the text changes in every culture,
whatever else it holds, so convert straight into the result. Only text without one goes on: ASCII-only text is
returned unchanged, and anything else takes the scratch-buffer path. The previous order scanned the whole text with
`Ascii.IsValid` first, which non-ASCII text failed at its end. Two alternating rounds, against the committed code:

| (absolute times; string's own times varied too much between runs for ratios) | Committed code | Now |
|---|---|---|
| ToUpperInvariant (NonAscii) at 256, .NET 8 | 137-151 ns | 105-122 ns |
| ToLowerInvariant (NonAscii) at 256, .NET 10 | 120-150 ns | 87-90 ns |
| ToUpperInvariant at 8, .NET 8 | 1.66x | 1.30x |
| ToLower at 256, .NET 10 | 1.19x | 1.02x |

**Tried, not kept:** moving the scratch-buffer path into a method of its own, so the ASCII path doesn't set up the
stack buffer. Within noise on .NET 8 and worse on .NET 10.

## Invariant casing (.NET 8: ToLowerInvariant 1.52x at 32, 1.24-1.39x at 256)

**Kept on .NET 8:** when the text changes and the culture is the invariant one, `System.Text.Ascii.ToUpper/ToLower`
converts the ASCII run in one pass, and the culture converts the rest from the first non-ASCII character. Two rounds
against the committed code: ToLowerInvariant 36.1-39.4 ns at 32 against 44.9-45.6 ns, 81.7-87.5 ns at 256 against
99.9-104.5 ns. ToUpperInvariant is level. At 8 both are level; the remaining ~9 ns there is the search for a letter to
change plus `string.Create`'s state.

**Not used on .NET 10:** its own conversion is as fast, and the extra check cost about 1 ns at 8.

## Invariant casing of non-ASCII text (.NET 8: 1.5-1.7x at every length)

The benchmark's non-ASCII text is ASCII ending in one `é`. A probe on .NET 8 (Stopwatch, 5 M calls) at 256: string
`ToLowerInvariant` 93 ns; `Ascii.ToLower` over the whole text, stopping at the `é`, 45 ns; the culture's span
conversion of the whole text 66 ns; the culture's conversion of the one leftover character 27 ns. So the kept
"ASCII run first, then the rest by the culture" pays more than the culture's own pass when the text is not all ASCII.

**Tried, not kept:** `Ascii.IsValid` first, the ASCII pass only for all-ASCII text and the culture for the whole of any
other. All-ASCII text got slower (8: 34.7-35.5 ns against 28.2-28.8; ToLowerInvariant at 256 88.9-113.6 against
76.1-77.8), and non-ASCII improved only partly and unevenly (ToLowerInvariant at 256 114.0 and 126.8 against 120.7 and
132.7).

**Next:** skip the ASCII pass when it stopped early only after a short run, or find what makes `Ascii.ToLower` slow on
text it can't finish.

**perf-ideas round (agent's diagnosis, from reading the code):** the ASCII gap at 8 and 32 is fixed cost: the
`ContainsAnyInRange` call, `string.Create` with a 32-byte tuple state passed through a delegate, and the `Ascii.ToLower`
entry. The non-ASCII gap is `Ascii.ToLower`'s slow exit on text it can't finish, plus a second public culture call
for the one leftover character.

**Tried, not kept:** `CaseConverted` writing into `StringFactory.AllocateForFill`'s string instead of `string.Create`
with a tuple state (all culture and invariant casing, .NET 8 and .NET 10). Mixed, in two rounds against the committed
code:
- Better on .NET 8: ToLowerInvariant non-ASCII at 32 74.2 and 69.6 ns against 92.3 and 79.6; ToUpperInvariant non-ASCII
  at 32 69.9 and 69.6 against 82.2 and 80.2; ASCII ToLowerInvariant at 8 and 32 about 2 ns faster.
- Worse: .NET 8 ToLowerInvariant at 256 81.3 and 80.8 against 76.7 and 72.9; .NET 8 ToLower (culture) at 32 46.9 and
  47.4 against 42.6 and 39.6; .NET 8 ToUpper (culture) non-ASCII at 8 65.4 and 64.3 against 46.1 and 53.8; .NET 10
  ToLowerInvariant non-ASCII at 256 90.5 and 84.6 against 77.9 and 75.7.

**Kept:** test the first character before the `ContainsAnyInRange` call (culture and invariant casing, .NET 8 and .NET
10): text that starts with a letter to change, the usual shape, skips the search call. Two rounds against the
committed code, 48 cases: 37 faster on average, 30 of them beyond the spread in both rounds. Examples: .NET 8
ToLowerInvariant 22.5-25.7 ns at 8 against 28.1-30.5, 31.3-32.2 at 32 against 36.9-39.8; ToUpperInvariant at 32
27.2-27.3 against 38.2-38.6; ToLowerInvariant non-ASCII at 256 101.5-103.8 against 125.9-134.1; .NET 10 ToUpper at 8
19.9-20.3 against 22.7-23.5. **Slower in both rounds:** .NET 8 ToUpper (culture) non-ASCII at 8, 52.0-57.5 against
45.2-48.0; .NET 10 ToLowerInvariant non-ASCII at 8, 40.8-42.1 against 37.9-39.2. That text takes the same path as
before (its first character is a letter to change too), so these may be layout; unconfirmed.

## Invariant casing of short text on .NET 8 (perf-ideas idea: an inline four-at-a-time ASCII loop)

**Kept (.NET 8 only):** up to 32 characters (`ShortInvariantCasing`), `ToUpperInvariant` and `ToLowerInvariant` check
and convert ASCII text four characters at a time as a `ulong` (a bit trick finds the letters to change in all four
lanes at once), in one method: no search call, no `string.Create` state, no `Ascii` conversion entry. A non-ASCII
character met before the first change sends the text to the general path; one met after it is converted, with the
rest, by the culture, as the general path does. Two rounds against the committed code:

| (ns) | New | Committed |
|---|---|---|
| ToLowerInvariant at 8 | 17.2, 17.3 | 25.0, 28.6 |
| ToUpperInvariant at 8 | 17.0, 17.1 | 22.7, 22.4 |
| ToLowerInvariant at 32 | 27.3, 26.0 | 32.1, 34.1 |
| ToUpperInvariant at 32 | 27.8, 27.9 | 26.7, 34.9 |
| ToLowerInvariant non-ASCII at 8 | 54.5, 43.2 | 60.2, 49.6 |
| ToUpperInvariant non-ASCII at 8 | 40.8, 41.3 | 53.3, 49.2 |
| ToUpperInvariant non-ASCII at 32 | 56.6, 55.1 | 68.5, 57.4 |
| **ToLowerInvariant non-ASCII at 32** | **73.0, 73.7** | **66.3, 68.9** |

String takes about 20 ns at 8 and 27-29 at 32, so ASCII text is now faster than string at 8 and level at 32. 256 does
not take the path and was within noise (one outlier of 156 ns). **Slower in both rounds:** ToLowerInvariant of
non-ASCII text at 32, by about 5 ns, unexplained: ToUpperInvariant of the same shape got faster. The limit of 32 was
not swept yet (the benchmarks have only 8, 32 and 256).

**Kept (.NET 8, the short path above):** characters U+0080 to U+00FF are cased from two 128-entry tables, filled once
from the runtime's own `ToUpperInvariant`/`ToLowerInvariant` of that range (so they follow ICU, NLS or invariant
globalization mode), instead of handing the rest of the text to the culture, whose call costs 27-37 ns for one
character. Later characters still go to the culture. A test checks each of the 128 characters alone and among other
text, both ways, against string. Two rounds against the committed code (string: about 42 ns at 8, 47-54 at 32):

| (ns) | New | Committed |
|---|---|---|
| ToLowerInvariant non-ASCII at 8 | 20.1, 18.8 | 54.7, 53.4 |
| ToLowerInvariant non-ASCII at 32 | 29.3, 29.5 | 72.4, 68.4 |
| ToUpperInvariant non-ASCII at 8 | 19.9, 24.1 | 39.5, 39.9 |
| ToUpperInvariant non-ASCII at 32 | 32.0, 29.7 | 55.3, 53.6 |

ASCII text level (one ToUpperInvariant run at 32 read 37.5, the other 26.7). 256 doesn't take the path: still
1.1-1.5x for non-ASCII text.

**Kept (.NET 8, longer text):** after the ASCII pass of the general invariant path stops at a non-ASCII character,
the rest goes through the Latin-1 table (ASCII by bit) up to the first character past U+00FF, which alone goes to
the culture. Two rounds against the committed code at 256: ToLowerInvariant non-ASCII 73.1 and 72.5 ns against 117.3
and 108.4 (string 85-86); ToUpperInvariant non-ASCII 77.3 and 72.2 against 112.4 and 112.9 (string 84-94). ASCII
text level.

## Ordinal casing of short text (.NET 8 and .NET 10: 1.3-1.5x at 8 and 32)

**Kept (.NET 10 only):** up to 32 characters (`ShortOrdinalCasing`), `ToUpperOrdinal` and `ToLowerOrdinal` check and
convert ASCII text four characters at a time, as the short invariant path does; a non-ASCII character goes, with the
rest, to `OrdinalCasing.Change`. The length check is in the two public methods, marked `AggressiveInlining`. Two rounds
against the committed code: at 8 16.1-16.6 ns against 24.7-26.1 (string 17-19); at 32 25.5-28.1 against 28.1-29.6;
non-ASCII at 8 30.5-32.9 against 33.9-38.4, ToUpperOrdinal non-ASCII at 32 42.1-43.5 against 50.7-62.4; 256 level.

**Tried, not kept on .NET 8**, three variants, each two rounds. 8 always gained (19.2-21.1 ns against 27.5-29.8), but
lengths that never take the new path got slower:
1. Limit 32, check inside `ChangeCaseOrdinal`: 32 about 2-3 ns slower (35.5-37.7 against 32.8-34.6); .NET 10 at 256
   about 5 ns slower (fixed by variant 3).
2. Limit 16, check in the public methods: 32 still about 2.5 ns slower although it no longer takes the path;
   ToUpperOrdinal at 256 76.0-82.0 against 72.6-74.8.
3. As 2 with `AggressiveInlining` on the public methods: 32 still 35.4-37.0 against 33.1-33.7; ToUpperOrdinal at 256
   78.2-82.4 against 71.9-76.0.
Not understood: the long path's code is unchanged, so it may be layout or the caller's inlining.

## ToString(Casing) on .NET Framework (4x string at 256)

**Kept (`STRINGLET_UNSAFE`):** for the invariant and ASCII casings, `CaseAsciiFramework` copies the unchanged prefix
with `Buffer.MemoryCopy` and flips letters four at a time (the lane trick of the short invariant path), per character
where a group holds non-ASCII. Invariant casing first checks that the rest of the text is ASCII (eight characters at a
time) and otherwise keeps the `TextInfo` path. The fields are copied to locals and checked against their own string.
Two rounds on net48 against the committed code: 8 41.8-42.9 ns against 139.3-140.7 (string, `Substring` plus
`ToUpperInvariant`, 88-92); 32 62.1-63.9 against 299.4-300.5 (string 143-146); 256 162.1-170.8 against
1768.5-1880.6 (string 429-491). Test: `TransformTests.ToStringWithCasingOfMixedTextMatchesString`.

## Ordinal casing on .NET Framework (1.5-2.6x string)

**Kept (`STRINGLET_UNSAFE`):** `ChangeCaseOrdinalFramework` finds the first change four characters at a time from the
pinned string, copies the prefix with `Buffer.MemoryCopy`, and flips ASCII letters as 64-bit lanes into
`new string('\0', n)`. From the first non-ASCII character on, the rest goes to `OrdinalCasing.Change` as before. The
fields are copied to locals and checked against their own string. Two rounds on net48 against the committed code:

| (ns) | 8 | 32 | 256 |
|---|---|---|---|
| ToUpperOrdinal | 40.3-41.7 against 97.9-98.3 (string 74-75) | 53.3-55.0 against 196.9-197.8 (109-115) | 190.7-199.8 against 970.9-979.7 (371-388) |
| ToLowerOrdinal | 40.9-41.4 against 103.4-110.3 (72-92) | 52.5-53.0 against 204.7-221.8 (112-116) | 192.3-197.7 against 1020.5-1097.2 (522-583) |
| ToUpperOrdinal non-ASCII | 98.0-98.3 against 134.0-137.6 (75-76) | 117.6-117.9 against 230.3-268.7 (115-154) | 261.4-267.4 against 1006.6-1050.1 (455-515) |

**Still open:** non-ASCII text at 8 and 32 (the remainder's portable span path and `Memory<char>.Span`).

## Invariant casing on .NET Framework (1.2-1.5x string)

**Kept (`STRINGLET_UNSAFE`):** `ToUpperInvariant` and `ToLowerInvariant` find the first change, then convert from the
pinned string: ASCII text through `CaseAsciiFramework` (as `ToString(Casing)`), other text through
`CaseLatinInvariantFramework`, which maps Latin-1 by `LatinInvariantCasing` (now also compiled for .NET Framework) and
hands the text from the first character past U+00FF to `TextInfo` as one string. When nothing changed (possible
only when the first candidate is not ASCII, for example a surrogate pair) it returns null and the old path returns
the view. Two rounds on net48 against the committed code:

| (ns) | 8 | 32 | 256 |
|---|---|---|---|
| ToUpperInvariant | 35.6-37.6 against 96.4-97.3 (string 73-76) | 49.1-49.8 against 155.3-160.1 (111-114) | 151.5-152.5 against 456.6-476.6 (385-415) |
| ToLowerInvariant | 37.5-37.6 against 98.5-99.9 (73-75) | 44.7-45.2 against 153.7-155.6 (112-117) | 148.4-155.6 against 583.3-600.5 (526-551) |
| ToUpperInvariant non-ASCII | 66.9-68.0 against 99.4-101.3 (76-77) | 82.4-83.4 against 161.6-162.1 (116-119) | 180.2-181.9 against 533.9-534.6 (463-524) |

`ToString(Casing)`, whose code is unchanged, was flagged slower in both rounds: 43.2-44.1 against 41.8-42.5 at 8, and
174.3-180.9 against 166.6-167.9 at 256. Probably layout; not confirmed.

**Tried on the way, not kept** (each two rounds on net48):
- Invariant casing through `CaseAsciiFramework` alone, falling back to the old path for non-ASCII: ASCII as above,
  but non-ASCII 15-20 ns slower than the committed code (the scan before the fallback).
- One method for ASCII and Latin-1 (`CaseAsciiFramework` with the table inside its loop): non-ASCII fast, but ASCII
  `ToString(Casing)` at 256 slower in four shapes: one loop (236 ns against 165-173), a lane loop with a per-group
  fallback (195-206), the same with a separate Latin-1 helper entered by `goto` (224-230), and an ASCII scan first
  with the committed loop inside (287). The .NET Framework JIT seems to handle the larger method worse.
