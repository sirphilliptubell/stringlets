# Proposal

## Why

`Stringlet.ReadLines` and `ReadLinesAsync` beat `File.ReadLines` on large files, but on short texts they pay a fixed cost
per call that `TextReader.ReadLine` does not. At 8 characters through a `StringReader` the reference benchmarks show
69.7 ns and 176 B against 12.5 ns and 32 B on .NET 10, 89.6 ns on .NET 8, and 220.7 ns against 55.7 ns on .NET Framework;
`ReadLinesAsync` takes 152.9 ns and 400 B against 37.1 ns and 176 B. Round 1 of performance parity
(`perf-parity-round-1`, task 3.4) set this rewrite aside as its own change.

## What Changes

- `ReadLines(TextReader…)`: the sequence, its enumerator and the block buffer become one object, which is its own
  enumerator. `ReadLines(path…)` keeps a sequence that reopens the file and creates that one object per enumeration.
- `ReadLinesAsync`: a hand-written async enumerator replaces the compiler's async iterator. `MoveNextAsync` completes
  synchronously, without allocating, when the next line is already in the current block or the reader's read completes
  synchronously; it allocates a state machine only when a read is actually pending.
- .NET Framework (netstandard2.0 build): searching a block for line ends reads the string and array directly instead of
  going through the portable span.
- Each step is measured on its own with only the `ReadLines`/`ReadLinesAsync` reference pairs, on the targets the step
  affects. What still trails `string` at short lengths afterwards is reported with numbers before any explanation is
  written.

No public API changes; lines, ownership, single enumeration, cancellation, block sizes and exceptions stay as specified.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `line-reading`: a new requirement limits the fixed allocation per call and forbids allocation by
  `MoveNextAsync` when a line is ready.

## Impact

- `src/Stringlet/Stringlet.ReadLines.cs`, `src/Stringlet/Internal/LineBlockBuffer.cs` (also compiled into consumers by
  Stringlet.Embedded).
- `tests/Stringlet.Tests/LineReadingTests.cs`: new allocation tests; existing tests must stay green.
- `benchmarks/results/*.json`, `docs/benchmarks-reference.md`, and possibly `benchmarks/coverage.json` for a remaining
  short-text gap.
