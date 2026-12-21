# line-reading Specification

## Purpose

Lets callers stream lines from a `TextReader` or a file as Stringlet views over shared block strings, instead of
reading the whole text into memory or creating one string per line.

## Requirements

### Requirement: Reading lines from a TextReader
`Stringlet.ReadLines(TextReader reader)` SHALL return an `IEnumerable<Stringlet>` that yields, in order, exactly the
lines a loop calling `reader.ReadLine()` until it returns `null` would return, with the same characters, on every
target. No yielded line is the null state.

#### Scenario: Lines match ReadLine
- **WHEN** `ReadLines` reads a `StringReader` over random text containing CR, LF, CRLF, empty lines, surrogate pairs
  and other characters
- **THEN** the yielded lines, converted with `ToString()`, equal the list a `ReadLine()` loop returns over the same text

#### Scenario: Empty input
- **WHEN** `ReadLines` reads a reader over `""`
- **THEN** it yields no lines

#### Scenario: Trailing terminator
- **WHEN** `ReadLines` reads `"a\nb\n"`
- **THEN** it yields `"a"` and `"b"` and nothing more

#### Scenario: Terminators only
- **WHEN** `ReadLines` reads `"\r\n\n\r"`
- **THEN** it yields three empty lines, as `ReadLine` does

### Requirement: Line terminators
A line SHALL end at CR, LF or CRLF, and CRLF SHALL count as one terminator even when its CR and LF arrive in separate
reads or blocks. NEL, LS, PS and FF SHALL NOT end a line. Terminators SHALL NOT be part of the yielded lines.

#### Scenario: CRLF split across blocks
- **WHEN** `ReadLines` reads `"ab\r\ncd"` with a block size of 3, so the CR ends one block and the LF starts the next
- **THEN** it yields `"ab"` and `"cd"`, with no empty line between them

#### Scenario: Other Unicode line breaks
- **WHEN** `ReadLines` reads `"a\u2028b\u0085c\fd"`
- **THEN** it yields that whole text as one line

### Requirement: Lines share block strings
Lines SHALL be views over strings that each hold a block of the text, and lines read from the same block SHALL share
that block's string. Allocation SHALL grow with the number of blocks read, not with the number of lines.

#### Scenario: Lines from one block share a string
- **WHEN** `ReadLines` reads a 1,000-character text of 100 lines with the default block size
- **THEN** every yielded line's `OriginalString` is the same string instance

#### Scenario: Allocation does not grow per line
- **WHEN** two texts of the same length that fit in one block, one with 10 lines and one with 2,000 lines, are each
  read to the end
- **THEN** the bytes allocated for the two reads differ by less than 1 KB

### Requirement: Block size
`ReadLines(TextReader reader, int blockSize)` SHALL read in blocks of about `blockSize` characters. The overloads
without it SHALL use a default block size that keeps each block string under 85,000 bytes, so blocks stay off the
large object heap, except when a single line is longer. A line longer than the block size SHALL still be yielded
whole, as one view.

#### Scenario: Long line
- **WHEN** `ReadLines` reads a 10,000-character line followed by `"\nx"` with a block size of 16
- **THEN** it yields the 10,000-character line whole, then `"x"`

#### Scenario: Default blocks stay off the large object heap
- **WHEN** `ReadLines` reads a 1 MB text of 80-character lines with the default block size
- **THEN** every distinct `OriginalString` among the yielded lines is shorter than 42,500 characters

#### Scenario: Invalid block size
- **WHEN** `ReadLines(reader, 0)` or `ReadLines(reader, -1)` is called
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `blockSize` at the call, before enumeration

### Requirement: Reader ownership and single enumeration
The `TextReader` overloads SHALL NOT dispose the reader. Their sequence SHALL be enumerable once: a second call to
`GetEnumerator` SHALL throw `InvalidOperationException`. A null reader SHALL throw `ArgumentNullException` with
parameter name `reader` at the call.

#### Scenario: Reader left open
- **WHEN** `ReadLines(reader)` is enumerated to the end and its enumerator disposed
- **THEN** the reader is not disposed and can still be read

#### Scenario: Second enumeration
- **WHEN** `GetEnumerator` is called twice on the same `ReadLines(reader)` result
- **THEN** the second call throws `InvalidOperationException`

#### Scenario: Stopping early
- **WHEN** a `foreach` over `ReadLines(reader)` breaks after the first line
- **THEN** the reader is positioned after the text of the last block read, and is not disposed

#### Scenario: Null reader
- **WHEN** `ReadLines((TextReader)null)` is called
- **THEN** it throws `ArgumentNullException` with parameter name `reader` without being enumerated

### Requirement: Reading lines from a file
`Stringlet.ReadLines(string path)` and `ReadLines(string path, Encoding encoding)` SHALL yield the same lines as
`File.ReadLines` with the same arguments, including its encoding detection and default. The file SHALL be opened when
enumeration starts and closed when enumeration ends or the enumerator is disposed. Each enumeration SHALL reopen the
file. Invalid arguments SHALL throw the exceptions `File.ReadLines` throws, at the call.

#### Scenario: Same lines as File.ReadLines
- **WHEN** a file is written in UTF-8 with a BOM, UTF-16 LE with a BOM, and UTF-8 without a BOM, and each is read with
  `Stringlet.ReadLines(path)`
- **THEN** each yields the same lines as `File.ReadLines(path)`

#### Scenario: Explicit encoding
- **WHEN** a Latin-1 file is read with `ReadLines(path, Encoding.Latin1)`
- **THEN** it yields the same lines as `File.ReadLines(path, Encoding.Latin1)`

#### Scenario: File closed after early exit
- **WHEN** a `foreach` over `ReadLines(path)` breaks after the first line
- **THEN** the file can then be opened for writing

#### Scenario: Enumerating twice
- **WHEN** the result of `ReadLines(path)` is enumerated twice
- **THEN** both enumerations yield all the lines

#### Scenario: Invalid path
- **WHEN** `ReadLines(null)` or `ReadLines("")` is called
- **THEN** it throws the same exception type and parameter name as `File.ReadLines` without being enumerated

### Requirement: Asynchronous reading
On net6.0 and later builds, `Stringlet.ReadLinesAsync` SHALL provide `TextReader`, `TextReader` with block size, path,
and path with encoding overloads, each taking an optional `CancellationToken` and returning
`IAsyncEnumerable<Stringlet>`. They SHALL yield the same lines as the matching `ReadLines` overload and follow the same
ownership, enumeration and argument rules. The netstandard2.0 build SHALL NOT have these members.

#### Scenario: Same lines as the synchronous reader
- **WHEN** `ReadLinesAsync` reads random text through a reader that completes reads asynchronously
- **THEN** the yielded lines equal those `ReadLines` yields for the same text

#### Scenario: Not on netstandard2.0
- **WHEN** a project compiles against the netstandard2.0 build
- **THEN** `Stringlet.ReadLinesAsync` does not exist

### Requirement: Asynchronous cancellation
`ReadLinesAsync` SHALL honor cancellation before each read, both through the token passed to the method and through
the token passed to `GetAsyncEnumerator` (for example with `WithCancellation`).

#### Scenario: Method token canceled
- **WHEN** the token passed to `ReadLinesAsync` is canceled while lines remain unread
- **THEN** the next `MoveNextAsync` that needs to read throws `OperationCanceledException`

#### Scenario: Enumerator token canceled
- **WHEN** the token passed through `WithCancellation` is canceled while lines remain unread
- **THEN** the next `MoveNextAsync` that needs to read throws `OperationCanceledException`

### Requirement: Short reads
Lines SHALL be the same however the reader splits its data across `Read` calls, including readers that return one
character per call.

#### Scenario: One character per read
- **WHEN** `ReadLines` reads random text through a reader whose `Read` returns at most one character
- **THEN** the yielded lines equal those of a `ReadLine()` loop over the same text

### Requirement: Performance
Reading lines from a file with `Stringlet.ReadLines` SHALL be at least as fast as `File.ReadLines` and allocate fewer
bytes, measured on the *Moby-Dick* benchmark text and on a large generated log.

#### Scenario: Benchmark against File.ReadLines
- **WHEN** the line-reading benchmarks run on .NET 10 for moby-dick and for the generated log
- **THEN** `Stringlet.ReadLines` has a mean time no higher than `File.ReadLines` and allocates fewer bytes

### Requirement: Line reading documentation
`docs/text-io.md` SHALL have a section on reading lines that shows `ReadLines` with a file and a reader, states which
terminators end a line, explains that a kept line holds its whole block alive and how `Detach()` or `StringletPool`
avoid that, gives the block size trade-off, and notes that async is net6.0+ only. `docs/benchmarks.md` SHALL publish
the benchmark results. The README SHALL link to the section from its feature table.

#### Scenario: Documentation section
- **WHEN** `docs/text-io.md` is read
- **THEN** it has a line-reading section with those points, linked from the README's feature table, and its code
  compiles in the documentation snippet tests
