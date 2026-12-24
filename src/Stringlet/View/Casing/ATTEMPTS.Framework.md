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
