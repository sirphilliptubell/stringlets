# Tasks

## 1. Block line reader (synchronous)

- [x] 1.1 Add the internal block reader in `src/Stringlet/Internal/` following design D1 and D7: a pooled `char[]`
  buffer filled until full or end of input, a held-back final CR, one string per block up to its last terminator,
  `IndexOfAny('\r', '\n')` scanning with CRLF skipped, the partial line moved to the front, and buffer doubling for
  a line longer than the block. Verify: builds for every target with no warnings.
- [x] 1.2 Add `src/Stringlet/Stringlet.ReadLines.cs` with `ReadLines(TextReader)` and `ReadLines(TextReader, int)` per
  D4 and D5: eager validation (`ArgumentNullException` for `reader`, `ArgumentOutOfRangeException` for `blockSize`),
  an internal enumerable that allows one `GetEnumerator`, a reader left undisposed, and the buffer returned on dispose.
  The default block size is 32,768 characters (D2). XML docs state the terminators, the difference from
  `EnumerateLines()`, single enumeration, and retention. Verify: builds with no CS1591 warnings.
- [x] 1.3 Add `LineReadingTests` for the TextReader scenarios in `specs/line-reading/spec.md` (empty input, trailing
  terminator, terminators only, CRLF split across blocks, other Unicode breaks, long line, invalid block size, reader
  left open, second enumeration, stopping early, null reader). Add a CsCheck property that compares `ReadLines` with a
  `ReadLine()` loop over random text (alphabet with CR, LF, `\f`, `\u0085`, `\u2028`, letters and surrogate pairs) with
  random block sizes from 1 to 64 and the default, through a `StringReader` and through a reader that returns at most
  one character per `Read`. Verify: pass on net48, net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.
- [x] 1.4 Add the block-sharing tests: one `OriginalString` for 100 lines in one block, every block string shorter than
  42,500 characters for a 1 MB text with the default size, and the 10-line versus 2,000-line allocation comparison
  (under 1 KB difference) in `AllocationTests`. Verify: pass on net8.0 and later targets.

## 2. File overloads

- [x] 2.1 Add `ReadLines(string path)` and `ReadLines(string path, Encoding encoding)` per D4 and D5: eager argument
  checks matching `File.ReadLines` (same exception types and parameter names), a `StreamReader` opened per
  `GetEnumerator` with UTF-8 default, BOM detection, `FileShare.Read` and `FileOptions.SequentialScan`, and closed on
  dispose. Verify: builds for every target.
- [x] 2.2 Add file tests in temp files: UTF-8 with BOM, UTF-16 LE with BOM and UTF-8 without BOM compared with
  `File.ReadLines`, Latin-1 with an explicit encoding (`Encoding.GetEncoding(28591)` on net48), file writable after an
  early `break`, two enumerations both complete, and null and empty paths matching `File.ReadLines`'s exceptions.
  Verify: pass on every test target.

## 3. Async overloads (net6.0+)

- [x] 3.1 Add the four `ReadLinesAsync` overloads under `#if NET6_0_OR_GREATER` per D6: eager validation, then a
  private `async IAsyncEnumerable<Stringlet>` that shares the block logic and fills the buffer with
  `ReadAsync(Memory<char>, CancellationToken)`, with `[EnumeratorCancellation]` combining the tokens and the path
  overloads opening the file with `FileOptions.Asynchronous`. Verify: builds for every target, and the netstandard2.0
  build has no `ReadLinesAsync`.
- [x] 3.2 Add async tests: the random-text property through a reader whose `ReadAsync` yields before completing,
  compared with `ReadLines`; cancellation through the method's token and through `WithCancellation`; the TextReader and
  file ownership rules; and a compile test that `ReadLinesAsync` is absent against netstandard2.0. Verify: pass on
  net8.0, net10.0 and net11.0, and the compile test passes. (Done as a reflection test in the shared suite, run by
  Stringlet.Tests.NetStandard against the netstandard2.0 build: same evidence, no extra project.)

## 4. Public API, embedding and surface

- [x] 4.1 Append the new members to each target's `PublicAPI.Unshipped.txt` (no `ReadLinesAsync` for netstandard2.0).
  Verify: no RS0016 or RS0017 warnings in a Release build.
- [x] 4.2 Check that the surface test and the embedding generator tests still pass with the new file (no new public
  types), and that the embedded test suite runs the line-reading tests. Verify: Stringlet.Tests, Stringlet.Embedded.Tests,
  Stringlet.Analyzers.Tests and Stringlet.Embedded.IntegrationTests pass.

## 5. Benchmarks and documentation

- [x] 5.1 Add `LineReadingBenchmarks`: for moby-dick and a generated log (`Datasets.Log`) written to temp files, count
  characters over every line with `File.ReadLines`, `File.ReadAllText` + `EnumerateLines`, and `Stringlet.ReadLines`
  with block sizes 8K, 16K and 32K; plus `ReadLinesAsync` against `File.ReadLinesAsync` on .NET 10. Run with the medium
  job on .NET 10. Verify: `Stringlet.ReadLines` at the default size has a mean no higher than `File.ReadLines` and
  allocates fewer bytes on both inputs; otherwise pause and report. If 8K or 16K is faster on both inputs, change the
  default (D2) and its XML docs.
- [x] 5.2 Add a README "Reading lines" section with a table-of-contents entry: a file example and a reader example, the
  terminators and how they differ from `EnumerateLines()`, single enumeration for readers, retention and `Detach()` /
  `StringletPool`, the block size trade-off, async on net6.0+ only, and the benchmark table with what it shows (fewer
  objects and bytes, bytes still about the size of the text). Add `ReadLines` to the "Additions beyond
  `System.String`" table. Verify: ReadmeSnippetTests pass.

## 6. Integration check

- [x] 6.1 Run the full Release test suite and `openspec validate add-line-reader --strict`. Verify: all pass.

## Workflow follow-up

- Commit, archive with spec sync, and push only when the user asks.
