# Attempted performance improvements

Performance improvements tried for members where Stringlet is slower than its BCL counterpart, worst first. Each was
changed, measured with `run --quick` on its own benchmark pairs, and kept only if the quick run showed it better.
Attempts that did not help are described with their numbers, so they are not tried again blindly.

Ratios are Stringlet time / BCL time at the 8 / 32 / 256 character lengths; `+N B` is extra allocation.

## By member family

A family with a folder of its own in `src/Stringlet/View/` keeps its attempts there: `ATTEMPTS.md`, and
`ATTEMPTS.Framework.md` for .NET Framework only.

| Family | Members |
|---|---|
| [Between](../src/Stringlet/View/Between/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Between/ATTEMPTS.Framework.md)) | Between, TryBetween, EnumerateBetween |
| [Casing](../src/Stringlet/View/Casing/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Casing/ATTEMPTS.Framework.md)) | ToUpper, ToLower and their invariant and ordinal forms, ToString(Casing) |
| [Comparison](../src/Stringlet/View/Comparison/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Comparison/ATTEMPTS.Framework.md)) | Equals, GetHashCode, Compare, CompareTo, CompareOrdinal |
| [ConcatJoinFormat](../src/Stringlet/View/ConcatJoinFormat/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/ConcatJoinFormat/ATTEMPTS.Framework.md)) | Concat, Join, Format |
| [EnumerateLines](../src/Stringlet/View/EnumerateLines/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/EnumerateLines/ATTEMPTS.Framework.md)) | EnumerateLines |
| [InsertRemove](../src/Stringlet/View/InsertRemove/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/InsertRemove/ATTEMPTS.Framework.md)) | Insert, Remove |
| [LinePosition](../src/Stringlet/View/LinePosition/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/LinePosition/ATTEMPTS.Framework.md)) | GetLineIndex, GetLinePosition |
| [Normalize](../src/Stringlet/View/Normalize/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Normalize/ATTEMPTS.Framework.md)) | Normalize, IsNormalized |
| [Pad](../src/Stringlet/View/Pad/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Pad/ATTEMPTS.Framework.md)) | PadLeft, PadRight |
| [ReadLines](../src/Stringlet/View/ReadLines/ATTEMPTS.md) | ReadLines, ReadLinesAsync |
| [Replace](../src/Stringlet/View/Replace/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Replace/ATTEMPTS.Framework.md)) | Replace, ReplaceLineEndings |
| [Search](../src/Stringlet/View/Search/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Search/ATTEMPTS.Framework.md)) | IndexOf, IndexOfAny, LastIndexOf, LastIndexOfAny, Contains |
| StartsEndsWith ([.NET Framework](../src/Stringlet/View/StartsEndsWith/ATTEMPTS.Framework.md)) | StartsWith, EndsWith |
| [Split](../src/Stringlet/View/Split/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Split/ATTEMPTS.Framework.md)) | Split, EnumerateSplit |
| [Trim](../src/Stringlet/View/Trim/ATTEMPTS.md) ([.NET Framework](../src/Stringlet/View/Trim/ATTEMPTS.Framework.md)) | Trim, TrimStart, TrimEnd |

## Thresholds

[thresholds.md](thresholds.md) lists every length at which a member changes algorithm: what runs on each side, how the value was
chosen, and whether either side has changed since.

## By topic

Families that have not moved yet, and changes that concern the whole library:

| File | Members |
|---|---|
| [regex.md](regex.md) | Split(Regex) |
| [encoding-and-enumeration.md](encoding-and-enumeration.md) | ToUtf8Bytes, EncodeToUtf8, EnumerateRunes, the char enumerator |
| [general.md](general.md) | Changes across the library, such as `[SkipLocalsInit]` |

New entries go at the end of the family's file, or of the topic's if the family has not moved.

## Loops

1. **.NET 10, worst ratios first** (the work list below). Its entries give the item numbers they cover.
2. **.NET 8, and size thresholds (ADR 0005).** Work list from the net8.0 results recorded at 4fec528, plus the
   members slow only at short lengths on net8.0 and net10.0. Each entry gives the quick-run numbers against the
   committed code in the same session.
3. **Later rounds**, one member at a time, some with ideas from the perf-ideas skill: each entry's heading names its
   goal.


## Work list of the first loop (.NET 10)

| # | Member | Before (net10.0) | Outcome |
|---|---|---|---|
| 1 | GetLineIndex | 8: 23.81x | kept: 8: 1.3 ns (was 7.1), level (scalar loop for views starting before char 32) |
| 2 | GetLinePosition | 8: 22.97x | kept: 8: 1.5 ns (was 7.4), level (same change) |
| 3 | Split (AnyOf) | 8: 3.92x +8B | partly: 8: 1.58x (was 3.92x) from the no-separator fix; four more attempts did not help (see attempts) |
| 4 | Split | 8: 3.38x +8B | kept: 8: 0.97x (was 3.38x), no-separator case returns the single piece directly |
| 5 | ReadLines | 8: 2.88x +80B | kept earlier tonight: StringReader read without copying (3.20x at 8, 0.80x at 256) |
| 6 | ReplaceLineEndings | 8: 2.67x, 32: 1.36x, 256: 1.29x | kept: 8: 1.05x (was 2.67x), 256: 0.97x (was 1.29x); 32 still 1.34x (see attempts) |
| 7 | Split (String) | 8: 2.44x +8B | kept: 8: 1.05x (was 2.44x), same change |
| 8 | EnumerateBetween (String) | 8: 1.81x | not improved: fixed ~20 ns in MoveNext not found yet (see attempts) |
| 9 | ReadLinesAsync | 8: 1.81x +24B | kept earlier tonight: hand-written async enumerator + StringReader path (1.81x at 8, 0.68x at 256) |
| 10 | Split (Regex) | 8: 1.77x | kept: 8: 0.82x (was 1.84x in the same quick run), 32 and 256 unchanged |
| 11 | ToUpper | 8: 1.75x, 32: 1.58x, 256: 1.48x | kept: ASCII path; 8/32/256 about 1.2x (committed code in the same session: 1.56/1.66/1.53x) |
| 12 | ToUpperInvariant | 8: 1.72x, 32: 1.56x, 256: 1.44x | kept: same change; about 1.2-1.5x at 8, 1.2-1.4x at 32 and 256 |
| 13 | ToLowerInvariant | 8: 1.71x, 32: 1.63x, 256: 1.39x | kept: same change; 1.33/1.17/1.16x (same-session baseline 1.73/1.54/1.40x) |
| 14 | ToLower | 8: 1.69x, 32: 1.50x, 256: 1.35x | kept: same change; about 1.15-1.2x |
| 15 | EnumerateBetween (IgnoreCase) | 8: 1.60x | not improved: same cause as item 8 (see attempts) |
| 16 | ToLower (NonAscii) | 256: 1.50x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 17 | ToLowerOrdinal | 8: 1.50x, 32: 1.35x | not improved: ASCII path was slower (see attempts) |
| 18 | EnumerateSplit | 8: 1.49x | not changed: fixed enumerator cost, needs an API decision (see attempts) |
| 19 | ToUpperOrdinal | 8: 1.49x, 32: 1.25x, 256: 1.21x | not improved: ASCII path was slower (see attempts) |
| 20 | Join | 8: 1.45x, 32: 1.48x | not improved (see attempts; one idea needs a decision) |
| 21 | Replace (String) | 8: 1.43x, 32: 1.41x, 256: 1.24x | kept: 0.73/0.87/0.72x (same-session baseline 1.41/1.37/1.24x) |
| 22 | Equals (IgnoreCase) | 8: 1.41x | not improved; level in the same-session baseline (see attempts) |
| 23 | ToUpper (NonAscii) | 8: 1.16x, 32: 1.37x, 256: 1.40x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 24 | Format | 8: 1.23x +40B, 32: 1.32x +88B, 256: 1.40x +536B | not changed: needs a span composite-format parser (see attempts) |
| 25 | Replace (IgnoreCase) | 256: 1.34x | kept: 0.82/0.98/0.83x (same-session baseline 1.06/1.20/1.29x) |
| 26 | EnumerateRunes | 8: 1.34x, 32: 1.15x | not improved: fixed ~3.5 ns at 8, level from 32 (see attempts) |
| 27 | EncodeToUtf8 | 8: 1.32x | not changed: ~2 ns wrapper cost; TryGetBytes conflicts with the spec (see attempts) |
| 28 | ToString (Casing) | 8: 1.31x | not improved (see attempts) |
| 29 | ToLowerInvariant (NonAscii) | 8: 1.31x, 32: 1.27x, 256: 1.22x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 30 | Replace | 32: 1.29x, 256: 1.19x | not improved; the same-session baseline was 1.11/1.17/1.19x (see attempts) |
| 31 | Normalize | 256: 1.29x | not changed: ASCII view check, 1.07-1.09x at 256 in the same session |
| 32 | EncodeToUtf8 (NonAscii) | 32: 1.25x | not changed: ~2 ns wrapper cost; TryGetBytes conflicts with the spec (see attempts) |
| 33 | IsNormalized (NonAscii) | 8: 1.10x +40B, 32: 1.25x +88B, 256: 1.20x +536B | kept: no longer allocates (+40/+88/+536 B gone), time level (1.07/1.04/1.14x) |
| 34 | Compare (IgnoreCase) | 8: 1.24x | not changed: ~3 ns of dispatch (see attempts) |
| 35 | LastIndexOf (String) | 32: 1.24x, 256: 1.14x | kept: 0.84/0.83/0.91x (same-session baseline 1.19/1.22/1.11x) |
| 36 | PadRight | 8: 1.24x | not improved: the same change measured no better (see attempts) |
| 37 | ToUpperInvariant (NonAscii) | 8: 1.17x, 256: 1.23x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 38 | EnumerateSplit (String) | 8: 1.23x | not changed: fixed enumerator cost, needs an API decision (see attempts) |
| 39 | PadLeft | 8: 1.21x | kept: about 1.0x at 8 and 32 (same-session baseline 1.14-1.33x / 1.18-1.52x) |
| 40 | Concat | 8: 1.20x | not changed: already the BCL call; AsSpan checks (see Join) |
| 41 | ToUtf8Bytes | 32: 1.16x | not changed: ~2 ns wrapper cost; TryGetBytes conflicts with the spec (see attempts) |
| 42 | EnumerateLines | 32: 1.15x | not changed: same per-line search as the BCL; view slicing (see attempts) |
| 43 | ToLowerOrdinal (NonAscii) | 8: 1.14x | not improved: ASCII path was slower (see attempts) |
| 44 | Normalize (NonAscii) | 8: 1.12x +40B, 32: 1.07x +88B, 256: 1.13x +536B | not improved: span normalization is 3-4x slower (see attempts) |
