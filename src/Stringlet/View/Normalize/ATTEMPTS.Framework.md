# Normalize and IsNormalized: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## IsNormalized and Normalize on .NET Framework (52-55x string at 256)

`string.IsNormalized` on .NET Framework is nearly free for ASCII text: the string caches whether it is ASCII. A view
of part of a string can't use that flag, so it scans.

**Kept (`STRINGLET_UNSAFE`):** the scan (`IsAsciiView`) reads eight characters at a time as two 64-bit values from the
pinned string, after checking the copied fields against their own string. Two rounds on net48 against the committed
code: IsNormalized 32 8.0-8.8 ns against 20.6-21.1, 256 20.6-20.7 against 150.2-151.3; Normalize 32 12.3-12.4
against 24.8-25.9, 256 27.2-27.6 against 150.3-150.9 (string about 3 ns at every length). Non-ASCII text gains too:
IsNormalized at 256 600 against 729-734, Normalize 1088-1109 against 1217-1249. 8 level.

## Form C of Latin text with accents (1.5x string, extra bytes)

**Kept (`STRINGLET_UNSAFE`):** as on .NET 8 (see [ATTEMPTS.md](ATTEMPTS.md)), text below U+0300 needs no check by the runtime.
`IsBelowCombiningMarksFramework` reads eight characters at a time: ASCII first, then from the first other character on a test with
a sum that sets bit 15 from U+0300 on. A probe on net48, ns, after against before (string): `IsNormalized` 8 10 against 64 (45),
256 35 against 283 (238), 2000 243 against 1766 (1547); `Normalize` 8 11 against 133 (93), 256 36 against 832 (757). ASCII, Greek
and decomposed text within 2 ns; decomposed at 2000 271 against 249.

**Tried, not kept:** the wider test for ASCII too: 256 34 against 21. A second scan from the start after the ASCII one: 2-6 ns
slower on Greek, 2196 against 1886 with a mark at the end of 2000 characters.

## ASCII text again (2.8-11x string)

**Kept (`STRINGLET_UNSAFE` for the first):** from 32 characters on, the ASCII scans read sixteen characters at a time; and the overloads without a
form start the scan directly (see [ATTEMPTS.md](ATTEMPTS.md)). A probe, ns, after against before (string): `IsNormalized` 8 6.5 against 10.3 (4.2),
32 7.1 against 11.7, 256 15.8 against 26.6, 2000 99 against 148; `Normalize` 8 5.1 against 10.2 (4.5), 256 16.9 against 26.5. About 4-5 ns is the
direct start, the rest the wider step. Accented text 1-4 ns faster, Greek and late combining marks level or up to 11 ns faster. In the
benchmarks 6.7/7.6/17.0 (string 3) and 7.8/8.6/18.3. What is left is the scan: `string` keeps a flag that says it is ASCII.

The step was swept from 16, 32, 48 and 64 characters: 32 is up to 1 ns better than 48 and 64 at 32-56, and 16 gains nothing more.

**Tried, not kept:**
- A last read that overlaps the one before, so no character is left for the loop at the end: alone 4-8 ns faster at 15, 31 and 127 characters,
  but in the member 1-2 ns slower at 2-32.
- The part for text that isn't ASCII in a method of its own: 1-2 ns slower at 2-32, accented text 2-13 ns slower up to 256.
- `Vector<ushort>` instead of 64-bit reads: 17-18 against 14-16 at 256, and slower at 32. Four vectors at a time from 128 characters on: 20 against
  26 at 512 and 57-68 against 100 at 2000, but level at 256 and 2 ns slower at 128. Only worth it for long text.

## Form C of text with combining marks (1.3-1.9x string, extra bytes for the copy of the view)

**Kept (`STRINGLET_UNSAFE`):** the tables of `FormC`, as on .NET 8 (see [ATTEMPTS.md](ATTEMPTS.md)), read from the pinned string. Two rounds,
ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| IsNormalized | 19 / 83-84 (51-52) | 21-22 / 126-128 (72-75) | 30-31 / 564-584 (286-300) |
| Normalize | 62 / 161-163 (126-129) | 78-79 / 249-251 (188-201) | 119-150 / 1063-1085 (806-844) |

ASCII and composed accents level.

**Costs, in a probe:** text that has to go to the runtime after all, because of two marks on a letter or another alphabet in the middle,
10-27 ns more at 8 and 32. `IsNormalized` of 2000 characters with an accent everywhere 304 against 260, since the rest is checked for
surrogates.

**Tried on the way:** four characters at a time without a wider step for ASCII: a mark at the end of 256 characters 63 against 28, and the
text for the runtime 100 ns more at 256.

## The two limits of 32 in form C

**Kept as they are.** Both were guessed. net48, ns, 1024 characters of ASCII with a mark at about every so many:

| | 3 | 6 | 12 | 20 | 40 | 100 |
|---|---|---|---|---|---|---|
| now | 9258 | 5737 | 3369 | 2270 | 1167 | 585 |
| `IndexOfNotBelow` without its wide step | 8812 | 5579 | 3322 | 2427 | 1423 | 841 |
| `Copy` with `MemoryCopy` from 16 | 9217 | 5782 | 3303 | 2160 | 1164 | 576 |

The wide step costs up to 5% where nearly every letter has a mark, and saves up to 30% elsewhere. `WideAsciiFrom`, the same step in other
methods, was not swept.
