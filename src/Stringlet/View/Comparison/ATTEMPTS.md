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

## Equals with OrdinalIgnoreCase, non-ASCII text, on .NET Framework (2.9x string at 8, +96 B)

**Kept (netstandard2.0 build only):** `EqualsCore` and the .NET Framework ASCII check take the views `in` (by
reference) instead of copying them. Two rounds on net48 against the committed code: ASCII 8 29.9 ns against
40.9-41.3, 32 42.5 against 53.5-53.6, 256 162.5-163.4 against 172.3-174.4; non-ASCII 8 80.6-80.8 against 91.2-91.4.
**Not kept on .NET 8 and .NET 10:** .NET 10 was slightly slower (ASCII at 8 8.0-9.1 against 7.9; non-ASCII at 8
37.1-41.5 against 35.3-35.9), .NET 8 within about 1 ns either way.
