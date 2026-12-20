# Proposal

## Why

Stringlet's zero-copy slicing only starts once the text is in a string, so today a file is read with
`File.ReadAllText` (the whole file in memory, on the large object heap past 85 KB) or with `File.ReadLines` /
`TextReader.ReadLine` (one new string per line, each then wrapped in a Stringlet). Neither streams text into Stringlet
views. Every README workload starts with `ReadAllText`, and logs or CSV exports bigger than memory can't be processed
at all.

## What Changes

- **New `Stringlet.ReadLines(TextReader)`** returning `IEnumerable<Stringlet>`. It reads the text in blocks, makes one
  string per block, and yields each line as a view into its block instead of creating one string per line.
  - Lines are exactly those a `TextReader.ReadLine()` loop returns: they end at CR, LF or CRLF, and a trailing
    terminator doesn't produce an extra empty line. A CRLF split across two blocks is still one terminator.
  - A line longer than a block is still yielded whole.
  - An overload takes the block size, to trade allocation count against how much text a kept line holds alive.
  - The caller owns the reader; it isn't disposed. The sequence can be enumerated once.
- **New `Stringlet.ReadLines(string path)` and `ReadLines(string path, Encoding)`**, mirroring `File.ReadLines`: the
  file is opened on enumeration, closed when enumeration ends or is disposed, encoding detection and defaults are the
  same, and each enumeration reopens the file.
- **New `Stringlet.ReadLinesAsync(...)`** for the same inputs, returning `IAsyncEnumerable<Stringlet>` with a
  `CancellationToken`, on net6.0 and later builds only.
- **README section** on reading files and readers, with the retention trade-off and benchmarks.

What to expect, so the README states it honestly: lines still occupy the same characters, now packed into block
strings, so bytes allocated drop only by the per-object overhead (12–15% measured on moby-dick and the generated log). The bigger
gains are far fewer objects for the GC, bounded memory compared with `ReadAllText`, and lines that are already
Stringlets.

Out of scope:
- The extra line terminators of `EnumerateLines()` (NEL, LS, PS, FF). These lines match `ReadLine`, which this replaces.
- A pull-style reader (`TryReadLine(out Stringlet)`), CSV or record parsing, and reading from `Stream`/`PipeReader`
  directly. They can be added later on top of the same block reading.
- Async on netstandard2.0, which would add `Microsoft.Bcl.AsyncInterfaces` to every netstandard2.0 consumer and
  embedder (see design D6).

## Capabilities

### New Capabilities
- `line-reading`: reading lines from a `TextReader` or a file as Stringlet views over shared block strings,
  synchronously on every target and asynchronously on net6.0+.

### Modified Capabilities
- None. `EnumerateLines()` over a Stringlet already in memory (`stringlet-string-api`) is unchanged.

## Impact

- **New code:** `src/Stringlet/Stringlet.ReadLines.cs` (public static members) and an internal block line reader.
- **Public API:** new static members on `Stringlet` in each target's `PublicAPI.Unshipped.txt`; no new public types.
- **Embedding:** the new file is embedded like the others. It uses only `System.IO` and, on net6.0+,
  `IAsyncEnumerable`, so no new embedding requirement.
- **Tests:** differential tests against a `ReadLine` loop with random text and tiny block sizes, readers that return
  short reads, the file overloads, async on net8.0+, and allocation tests.
- **Benchmarks:** against `File.ReadLines` and `ReadAllText` + `EnumerateLines`, on moby-dick and a large generated
  log, plus a streaming variant of the log workload.
- **No new dependencies.** Not breaking.
