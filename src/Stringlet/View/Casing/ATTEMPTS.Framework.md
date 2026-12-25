# Casing: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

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

## Casing by culture (ToUpper and ToLower 1.2-1.35x string, extra bytes; ToString(Casing) by culture up to 30x)

**Kept (`STRINGLET_UNSAFE`):** `CultureCasing` keeps, for up to eight cultures, the upper and lower case of the characters that
occur, in pages of 256 filled from the culture's own `TextInfo`, and converts from the pinned string: ASCII four characters at a
time (not in the Turkish and Azeri cultures, where it reads the tables), the rest from the pages. Before, the view was copied to a
string for `TextInfo`. This rests on .NET Framework casing each character, and each surrogate pair, whatever stands around it:
in all 915 cultures, 2.7 million random texts with combining marks, sigmas and dotted letters gave no exception, and there were
three different mappings (Turkish and Azeri, invariant, the rest). A high surrogate with pairs that change case (Deseret) still
sends the text to `TextInfo` as a copy, as does a ninth culture. The invariant culture uses the tables too, which replaced its
own methods for Latin-1. Two rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| ToUpper, ToLower | 54-56 / 126-132 (97-99) | 59-66 / 165-173 (131-138) | 146-157 / 544-561 (482-496) |
| the same, with accents | 64-66 / 126-132 (96-100) | 69-79 / 166-174 (132-144) | 155-163 / 541-616 (478-544) |
| ToUpperInvariant, ToLowerInvariant | 36-38 / 36-38 (68-71) | 41-44 / 45-49 (109-114) | 128-129 / 149-162 (367-535) |
| the same, with accents | 44-48 / 59-61 (73-75) | 50-52 / 69-72 (106-116) | 133-143 / 166-177 (455-592) |
| ToString(Casing.UpperInvariant) | 32 / 40-41 (87-89) | 46 / 49 (139-144) | 144-148 / 162-213 (431-457) |

A probe of `ToString(Casing)` with other casings and text, before against after: `Casing.Upper` of words 177 against 77 at 8 and
1925 against 170 at 256; of Greek 95673 against 3522 at 2000, where the search for the first change and the conversion both called
the culture for each character.

**Costs:** upper-casing long text in an alphabet past Latin-1: Greek at 300 characters level, at 2000 3496 against 3235, and 3459
against 3051 for a whole string, which was not copied before. `ToString(Casing)` in ASCII or invariant casing of 2000 characters
that don't change: 2030 against 1720-1730.

**Tried on the way, not kept:**
- ASCII text only, or ASCII and Latin-1 through the invariant methods, with a copy for the rest: that other text paid 10-18 ns
  for the check, also after trimming the calls, and long accented text went from 555 to 703 ns at 256 in one form.
- One loop with the page looked up for each character: accents at 2000 4384 against 3264. Pages without case not marked: Chinese
  at 2000 8384 against 3430 (now 2832). The marks tested before the current page: unchanged text at 256 585 against 261.
- Sending long text whose first change is past Latin-1 to the culture: slower than converting it (718 against 548 at 257), for a
  reason not found.
- `ToString(Casing)` with the culture's branch inlined: ASCII at 8 57 against 41. All of it through the tables: 45 against 41.

## CopyTo, TryCopyTo and the builders' Append with a Casing

**Kept (`STRINGLET_UNSAFE`):** `CasingCore.Convert` over spans reads the culture's tables (`CultureCasing.TryConvert`), and
ASCII casing flips letters four at a time (`CultureCasing.ConvertAscii`). Before, it read and wrote portable spans one character
at a time, with a `TextInfo` call for each that isn't ASCII. A probe on net48, ns, before against after:

| | 1 | 8 | 32 | 256 | 2000 |
|---|---|---|---|---|---|
| TryCopyTo, Upper, words | 65 / 79 | 112 / 79 | 301 / 89 | 1937 / 151 | 14217 / 580 |
| TryCopyTo, Upper, accents | 65 / 78 | 217 / 101 | 547 / 143 | 3545 / 434 | 27180 / 2633 |
| TryCopyTo, Upper, Greek | 121 / 95 | 469 / 110 | 1605 / 155 | 12146 / 512 | 94960 / 3338 |
| TryCopyTo, UpperAscii, words | 37 / 39 | 47 / 40 | 89 / 48 | 427 / 125 | 3016 / 670 |
| StringletBuilder.Append, Upper, words | 111 / 119 | 160 / 121 | 349 / 129 | 1973 / 202 | 14251 / 636 |

**Cost:** 3-13 ns for one character.

**Tried on the way, not kept:** ASCII casing as runs of ASCII groups with a second loop between them. Leaving that loop after four
characters made Greek 3007 against 2514 at 2000; after two, three or eight ASCII characters in a row made accents 2888-3810
against 1531 now.

## Ordinal casing of accented text (1.3x string at 8)

**Kept:** from the first character outside ASCII on, the text is converted from the pinned string (`OrdinalCasing.ChangePinned`), with
the page tables described in `ATTEMPTS.md`, instead of through spans. Two rounds, ns, after against before (string): `ToUpperOrdinal`
non-ASCII 8 51-52 against 97-99 (74-77), 32 62-64 against 112-116 (111-120), 256 200-203 against 243-245 (441-464); `ToLowerOrdinal`
the same. ASCII text is about 11 ns faster at 8 and 32, since the method has no span locals left to clear. In a probe, text with an
accent every few characters is 2.5 to 5 times faster, and Greek with spaces 4 to 20 times. Still slower than string: 2000 characters
that start with an accent (2190 against 2080), and French text at 256 (430-446 against 401-407) and at 2000 (3018-3061 against 2621-2680).
