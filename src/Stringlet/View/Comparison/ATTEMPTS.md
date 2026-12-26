# Comparison: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

## Equals and Compare with OrdinalIgnoreCase (items 22, 34)

**Tried, not kept:** an explicit `OrdinalIgnoreCase` case in `EqualsCore`, checking the lengths first and passing a
constant comparison to the span `Equals`. No gain: `Equals` at 8 read 1.28x against 0.88x for the committed code in
the same session (a ~3 ns difference either way, at the edge of noise). The same session read the committed `Equals`
as level at 8, 32 and 256, so item 22 may not be a real gap. `Compare` reads 1.24-1.28x at 8 in both runs: one
`switch` in `MemoryExtensions.CompareTo` more than `string.Compare`, about 3 ns. Not changed.

## CompareOrdinal (.NET 8: 1.91x at 8, 1.83x at 32)

**Kept on .NET 10:** up to 32 common characters, compare four characters at a time as one 64-bit value (as
`string.CompareOrdinal`'s own helper does) instead of `SequenceCompareTo`.
- Single-step sweep, 4-at-a-time against span: it wins at every length up to 32 on .NET 10 (at 32: 6.6 against
  10.0 ns), and the span compare wins from 33.
- Quick run against the committed code: 0.72/0.82/0.76x (was 1.02/0.93/0.77x).

**Not kept on .NET 8:**
- In the probe it matched string's helper up to 32 (at 8: 5.8 ns against span's 8.6). In BenchmarkDotNet, 8 went
  from 1.67-1.81x to 1.15x.
- But 256, which never takes the new path, went from 20-21 ns to 24.5-25.8 ns in four runs out of four.
- Marking the short path `NoInlining` lost the gain at 8 (1.42x) and left 256 at 25 ns.
- A probe of the public method showed no 256 difference (23.0 against 22.2 ns), so the cause wasn't found.
- What remains on .NET 8 is a fixed ~4 ns: passing two 16-byte views and building two checked spans, against
  string's two references.

**Kept later (.NET 8 and later):** `CompareOrdinal(a, b)` is inlined, so neither view is copied for a call. Two rounds, ns, after
against before (string): .NET 8 8 7.0-7.2 against 9.0-9.6 (5.0), 32 8.0-8.6 against 10.0-10.8 (7.4-7.7); .NET 10 level at every length.
In a probe with a difference in the first, second or last character, or none, .NET 8 took 3 less and .NET 10 2 less at every length.

**Cost:** 256 on .NET 8 21.2-21.3 against 19.9-20.2 in the benchmark, though 3 less in the probe.

## Equals with OrdinalIgnoreCase, non-ASCII text, on .NET Framework (2.9x string at 8, +96 B)

**Kept (netstandard2.0 build only):** `EqualsCore` and the .NET Framework ASCII check take the views `in` (by
reference) instead of copying them. Two rounds on net48 against the committed code: ASCII 8 29.9 ns against
40.9-41.3, 32 42.5 against 53.5-53.6, 256 162.5-163.4 against 172.3-174.4; non-ASCII 8 80.6-80.8 against 91.2-91.4.
**Not kept on .NET 8 and .NET 10:** .NET 10 was slightly slower (ASCII at 8 8.0-9.1 against 7.9; non-ASCII at 8
37.1-41.5 against 35.3-35.9), .NET 8 within about 1 ns either way.

## Compare with OrdinalIgnoreCase (1.2-1.4x string at 8)

**Kept (.NET 8 and later):** the runtime compares one character at a time. `CommonIgnoringCase` skips what the texts have in common in
vectors, from 8 characters on, where characters are equal or the same ASCII letter in different cases. A loop then compares ASCII
characters, as the runtime does, and leaves the rest to the runtime at the first other character. Two rounds, ns, after against before
(string):

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET 8 | 11 / 17 (12-13) | 12-13 / 39 (34-35) | 38 / 284-305 (309-325) |
| .NET 10 | 7 / 15 (12) | 8 / 64 (57-59) | 30-31 / 533-540 (512-523) |

In a probe of a version that differs only in when it makes the mask, equal accented text of 32 characters took 16-19 against 59-68. A
difference in the first character is level (.NET 8 11, .NET 10 10), and in the last of 8 up to 1.5 ns slower on .NET 8.

**Costs, in that probe:** text of 4 to 7 characters with an accent, and Greek, 2-7 ns more, on .NET 8 up to 13 at 16 characters.

**Tried on the way:**
- The runtime for everything after the common part: a difference in the first character 16-19 against 10-11, which is what sorting mostly
  meets. Hence the look at the first character and the loop.
- The start of the vector that differs instead of the exact character: .NET 8 22 against 16 for a difference in the last of 8.
- The mask that gives the exact character made for each vector, not only for the one that differs: 256 46-47 against 38 on .NET 8, 38 against
  30 on .NET 10.

## Equals with OrdinalIgnoreCase in the same vectors (.NET 10: 1.4x string at 8)

**Tried, not kept:** `CommonIgnoringCase` in `EqualsCore`, with the runtime for text under 8 characters and for what follows a difference
outside ASCII.

- .NET 10, benchmark, ns, after against before (string): 8 7-8 against 8-9 (9-12), 32 9 against 9 (8-9), 256 31 against 52 (51-52), accented
  8 21 against 35, 256 43-47 against 74-76. In a probe: 4 to 7 characters 11-13 against 6-8, 16 to 32 ASCII characters 15-18 against 9-13,
  Greek of 8 to 32 characters 21-25 more. Short keys are what this comparison mostly meets.
- .NET 8: 8 10 against 6 (5), 32 12 against 10 (8-9), 256 37 against 43-45. The runtime's own comparison is already in vectors there.
- Without a look at the first character: a difference there 21-22 against 10-12 on .NET 10.

## Compare and CompareTo inlined (.NET 8: 1.14x string at 8, 1.13x at 32)

**Kept on .NET 8:** `Compare(a, b)`, `Compare(a, b, comparisonType)` and `CompareTo` are inlined, as `CompareOrdinal` is, so no view is
copied for a call and a constant comparison type leaves only its own case. Two rounds, ns, after against before (string): `Compare` 8
51 against 55-56 (43-44), 32 73 against 82 (75-77), 256 level; `CompareTo` 8 55-56 against 60 (55-57), 32 78-84 against 83 (77-80);
ignoring case up to 1 less. In a probe with a comparison type that isn't constant, ordinal took 3 less, ignoring case 2 less and by
culture between 1 less and 3 more (at 32); sorting 200 views took 96-109 us against 96-113.

**Not kept:** .NET 10 was level at every length, and .NET Framework 3 to 5 ns slower at 8 and 32: it copies the views when it inlines
the call as well.
