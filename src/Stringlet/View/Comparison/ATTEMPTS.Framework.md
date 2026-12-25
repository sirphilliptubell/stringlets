# Comparison: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Equals with OrdinalIgnoreCase, non-ASCII text, on .NET Framework (2.9x string at 8, +96 B)

**Kept:** text that the ASCII check can't decide compares the two ranges in place with
`string.Compare(strA, indexA, strB, indexB, length, OrdinalIgnoreCase) == 0` (equal lengths) instead of copying both
views to strings for `string.Equals`. No unsafe code; it applies to every netstandard2.0 run. Two rounds on net48
against the committed code: 8 108.9-109.2 ns against 142.8-143.4 (string 48-49); 32 164.9-166.2 against 238.1-240.3
(string 89-90); 256 805.3-808.9 against 1120.0-1150.0 (string 572-582). The two copies (96 B at 8) are gone.

**Still open:** the ASCII check itself (`AsciiIgnoreCase.TryEquals` over portable spans) costs most of the rest: ASCII
text at 8 is 43 ns against string's 15.

**Kept (`STRINGLET_UNSAFE`):** on .NET Framework the ASCII check reads the pinned strings four characters at a time,
lower-casing both sides by lanes only where they differ (`TryEqualsAsciiIgnoreCaseFramework`). Two rounds on net48
against the committed code: ASCII 8 41.2-41.8 ns against 43.3-43.7 (string 15-16), 32 53.6-53.7 against 59.1-59.6,
256 175.2-178.4 against 210.3-211.7 (string 222-227); non-ASCII 8 90.8-91.6 against 107.6-108.4, 256 749-766
against 805-824. Test: `EqualityTests.IgnoreCaseEqualityOfMixedTextMatchesString`.

**Tried, not kept:** skipping the ASCII check on .NET Framework and calling the range `string.Compare` directly:
non-ASCII 8 68.4-68.9 against 109.6-109.8, but ASCII much slower (8 66.9-67.4 against 43.6-43.9; 256 594-605 against
214-215). The range comparison has no ASCII fast path; `string.Equals` uses the string's cached ASCII flag.

## Compare with OrdinalIgnoreCase (2.6x string at 8, 1.4x at 32)

**Kept (`STRINGLET_UNSAFE`), in two steps:**

1. The ASCII comparison reads the pinned strings four characters at a time (`TryCompareAsciiIgnoreCaseFramework`), as Equals
   does: 28 ns against 42 at 8.
2. The branches that need spans moved out of line (`CompareSpans`, `TryCompareSpansIgnoreCase`). With them inline, `Compare`
   had span locals, which .NET Framework clears on every call: 6-7 ns more at every length, 23 against 16 for empty views.

Two rounds on net48, ns: 8 22 against 42 (string 16); 32 35 against 57 (42-59); 256 164-165 against 211-214 (372-388).
A probe with the first difference at the start, middle or end, equal text, and accented text gained at every length from 0 to
256. `Compare` with Ordinal and with a culture: level.

**To try:** step 2 in other members whose fast path returns without a span (`Equals`: see the next entry). The range overload
of `Compare` still uses the span version.

## Equals with OrdinalIgnoreCase (1.9x string at 8)

**Kept:** the branches of `EqualsCore` that need spans moved out of line (`SequenceEqualSpans`, `TryEqualsSpansIgnoreCase`),
as in Compare above. Two rounds on net48, ns: ASCII 8 23 against 30 (string 16), 32 35-36 against 43, 256 158-159 against
164-168 (224-226); non-ASCII 8 72-73 against 81-82, 32 125 against 136-140, 256 level. A probe gained 6-7 ns on most texts
up to 32 characters, wherever the first difference was. Ordinal level or slightly faster.

## CompareOrdinal (2.1x string at 8 and 32, 1.4x at 256) and Compare with Ordinal

**Kept (`STRINGLET_UNSAFE`):** `CompareOrdinalFramework` compares the pinned strings eight characters at a time up to 256
characters in common, and from 257 with `SequenceCompareTo` over the pinned pointers, unless the first four already differ.
`CompareOrdinal` used `string.CompareOrdinal` over the common range; `Compare` with Ordinal used portable spans.

`CompareOrdinal`, two rounds on net48, ns: 8 17.5 against 18.3 (string 7.8); 32 20.9 against 21.6 (9.4); 256 36.9 against 57.9
(39-40). A probe (`Compare` with Ordinal has no benchmark), equal text / last character differs, after against before:

| Characters | `CompareOrdinal` | `Compare`, Ordinal |
|---|---|---|
| 0 | 14 / 12 | 15 / 30 |
| 8 | 16 / 18, 17 / 18 | 16 / 31, 17 / 32 |
| 32 | 17 / 21, 19 / 21 | 18 / 32, 20 / 35 |
| 128 | 25 / 36, 27 / 33 | 26 / 37, 27 / 40 |
| 320 | 45 / 65, 49 / 65 | 47 / 46, 50 / 48 |
| 1000 | 86 / 152, 89 / 152 | 87 / 92, 91 / 93 |

**Tried, not kept:** four characters at a time: 23 against 20 at 64 and 56-64 against 34-37 at 256. Vectors at every length: 30-33 at 8.

**Still open:** 2.2x string at 8. A comparison that the first character decides also takes 15, against 3 for string, so what is
left is passing two views, their checks and pinning.

## Equals, ordinal (2.2x string at 8, 1.8x at 32)

**Kept (`STRINGLET_UNSAFE`):** `EqualsPinned` compares the pinned strings eight characters at a time up to 288 characters, and
from 289 with `SequenceEqual` over the pinned pointers, unless the first four already differ. It replaces
`string.CompareOrdinal` over the ranges (portable spans from 48 characters), also in `==` and in `Equals` with Ordinal. Two
rounds on net48, ns: 8 8.6 against 10.7-11.2 (string 4.9); 32 10.1 against 13.4 (7.5); 256 25 against 31 (26-27).

A probe, equal text / first character differs, after against before (string): 0 characters 3 / 4 (4); 48 10 / 20, 7 / 19 (9, 4);
128 15 / 24, 7 / 19 (16, 4); 1000 71 / 69, 7 / 19 (90, 4). `Equals` with Ordinal: 11 against 23 at 8. Equal text of 320-400
characters takes 2-3 ns more than before.

**Tried, not kept:** vectors from 16 characters: 22-23 against 10 at 32. Choosing between the pinned and the span comparison inside
`EqualsCore`: `Equals` with OrdinalIgnoreCase on non-ASCII text read 3-5 ns slower. With the choice out of line
(`EqualsOrdinal`) the benchmark still reads 75 against 70 at 8 and 125 against 120 at 32, though nothing on that path changed; a probe
of the same comparison with other text was 0-2 ns apart, so this looks like code placement.

## Compare, CompareTo and Equals by culture (1.5-1.7x string at 8 and 32, extra bytes)

**Kept (all builds for netstandard2.0, no unsafe code):** `CompareInfo.Compare` with an offset and a length for each string, in
`CompareRanges`, instead of copying both views to strings. The same call answers `Compare` ignoring case when the text isn't
ASCII, and the overloads with indexes. Two rounds on net48, ns, after against before (string): `Compare` 8 105-108 against 124-126
(79-84); 32 128-133 against 155-160 (103-105); 256 310-312 against 392-397 (294-296). `CompareTo` the same within 5 ns. No bytes
allocated; before, two strings.

Two whole strings go to `string.Compare`, 5 ns faster than the ranges, and so do two empty views (12 against 103 ns), which it
answers at once.

The 20 ns that remain at 8 characters are the range checks in `CompareInfo` and passing the views.

## GetHashCode ignoring case (2.7x string at 8 and 32, 2.1x at 256, extra bytes)

**Kept (all builds for netstandard2.0; the pinned loop with `STRINGLET_UNSAFE`):** a port of .NET Framework's hash, checked against
the runtime once per process, as the ordinal hash is. Before, the view was copied to a string for `StringComparer`. The hash is
`h = h * 33 ^ c` from 5381 over the upper-case characters, up to the first `'\0'`. A character's upper case is read from the
runtime's own hash of that character, in pages of 256 filled when needed, so it doesn't depend on a table of ours. A high
surrogate is checked once for pairs that change case; text with one that has some still goes to the runtime. Two rounds on net48,
ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| ASCII | 20 / 71-72 (23-24) | 41-42 / 122 (41) | 247-248 / 578-590 (276-290) |
| with accents | 24 / 107 (58-59) | 46 / 197-199 (104-106) | 259 / 1206-1215 (728-741) |

No bytes allocated. A probe with Greek text and emoji of 0 to 2000 characters gained at every length too.

**Tried on the way, not kept:** ASCII text only: 10-20 ns lost on other text for the attempt. Looking the page up for every
character: 2000 characters of Greek 6823 against 5863 before the change (now 4600).

## GetHashCode (1.4x string at 8 and 32, 1.5x at 256)

**Kept (`STRINGLET_UNSAFE`):** the 64-bit port reads the pinned string from 5 characters on (`Legacy64Pinned`). Two rounds on net48,
ns, after against before (string): 8 9 against 10 (6); 32 20 against 26 (16); 256 127-130 against 178 (121-124).

**Tried, not kept:** four characters at a time as one `ulong`, with one test for `'\0'`: 256 characters 159 against 171, where the
plain loop over two characters takes 123.

The 32-bit port still uses the string indexer.

## CompareOrdinal and Compare with Ordinal over ranges (3.4x and 2.7x string at 8; no reference benchmark)

**Kept (`STRINGLET_UNSAFE`):** both go straight to `CompareOrdinalFramework` with the ranges' own numbers instead of making two views
first, and the fallback of `CompareOrdinal` is a method of its own. A probe on net48, ns, after against before (string):
`CompareOrdinal` 8 19-22 against 28 (8), different at the first character 16 against 25 (6), 256 36-41 against 44 (45); `Compare`
8 28 against 34 (13), 256 44 against 56 (50). At 2000 level to 5 ns more.

**Tried, not kept:** the same with the fallback left inside `CompareOrdinal`: level, since .NET Framework makes room for the
fallback's views and clears it on every call.

## Equals with OrdinalIgnoreCase: accented text in place (1.5x string at 8, 1.3x at 256)

**Kept (`STRINGLET_UNSAFE`):** the ASCII check used to give up at the first character outside ASCII, and `string.Compare` started again from
the beginning. `EqualsIgnoreCaseFramework` now goes on from there: `ComparePairsIgnoreCase` skips equal characters four at a time and looks
up different ones in `IgnoreCasePairs`. The runtime takes over for halves of a pair that differ, and after 4 pairs outside ASCII that
differ in case when more than 24 characters are left. Two rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| ASCII | 13-14 / 22-23 (15) | 25 / 34 (32) | 139-140 / 155 (219-222) |
| Accented | 27 / 72-73 (47-48) | 36-39 / 124-130 (87-88) | 156-157 / 724-728 (567) |

In a probe, different Chinese texts 20 against 53, equal accented text 14-17 against 25-31 up to 32 characters.

**Costs, in that probe:** text whose letters are mostly outside ASCII, and all differ in case: Greek 16 to 32 characters 123 and 166 against 107
and 153, Cyrillic 150 and 202 against 125 and 186. At 4 to 8 characters it gains, at 256 it is level.

**`IgnoreCasePairs`, also used by the searches:**
- Its hash put the 64 pairs of the Russian alphabet in 15 of 256 places, so nearly every character asked the runtime again: 11.7 us
  for 256 Cyrillic characters. A multiplicative hash gives them 64. `IndexOf` with accented text pays 1-3 ns for it.
- Chinese, Japanese and Korean characters have no case, so different ones are answered without the tables, which they would fill.

**Tried on the way:**
- Always finishing in place: 256 Greek characters 1410 against 817, 256 with many accents 687 against 557.
- The strings pinned inside `ComparePairsIgnoreCase` instead of pointers as parameters: 256 with emoji 627-637 against 291, equal text 122
  against 50 in one version. The JIT keeps more of its locals on the stack then.
- Taking over with 9 or more characters left: accented 32 129 against 106-120.
