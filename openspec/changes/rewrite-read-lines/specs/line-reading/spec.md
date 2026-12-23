## ADDED Requirements

### Requirement: Fixed cost per call
Besides the block strings, a `ReadLines(TextReader)` call enumerated to the end SHALL allocate at most 96 bytes, and a
`ReadLinesAsync(TextReader)` call at most 160 bytes when every read completes synchronously, in a 64-bit process on
.NET 8 and later. A `MoveNextAsync` call that yields a line already read into the current block SHALL complete
synchronously and allocate nothing.

#### Scenario: Fixed allocation of a synchronous read
- **WHEN** `ReadLines(new StringReader(text))` is enumerated to the end for a 2-line text that fits in one block, after
  a warm-up call
- **THEN** the bytes allocated, less the `StringReader` and the block string, are at most 96

#### Scenario: Fixed allocation of an asynchronous read
- **WHEN** `ReadLinesAsync(new StringReader(text))` is enumerated to the end for a 2-line text that fits in one block,
  after a warm-up call
- **THEN** the bytes allocated, less the `StringReader` and the block string, are at most 160

#### Scenario: A ready line costs nothing
- **WHEN** `MoveNextAsync` is called while the current block still holds an unread line
- **THEN** the returned `ValueTask<bool>` is already completed with `true`, and the call allocated no bytes

### Requirement: A StringReader is read without copying
When the reader passed to `ReadLines` or `ReadLinesAsync` is exactly a `StringReader` (not a type derived from it), its
remaining text SHALL be read with `ReadToEnd` as the only block, and the lines SHALL be views of that string, which is
the reader's own string when nothing has been read from it yet. The block-size limits do not apply to this block: it is
the caller's existing string, so no large block is allocated.

#### Scenario: Lines are views of the reader's string
- **WHEN** `ReadLines(new StringReader(text))` is enumerated
- **THEN** every line's `OriginalString` is `text` itself, and the reader is at its end

#### Scenario: A partly read StringReader
- **WHEN** one line has been read from a `StringReader` before `ReadLines` is called on it
- **THEN** `ReadLines` yields the remaining lines

## MODIFIED Requirements

### Requirement: Block size
`ReadLines(TextReader reader, int blockSize)` SHALL read in blocks of about `blockSize` characters. The overloads
without it SHALL use a default block size that keeps each block string under 85,000 bytes, so blocks stay off the
large object heap, except when a single line is longer. A line longer than the block size SHALL still be yielded
whole, as one view. A `StringReader` is read as one block instead (see "A StringReader is read without copying").

#### Scenario: Long line
- **WHEN** `ReadLines` reads a 10,000-character line followed by `"\nx"` with a block size of 16
- **THEN** it yields the 10,000-character line whole, then `"x"`

#### Scenario: Default blocks stay off the large object heap
- **WHEN** `ReadLines` reads a 1 MB text of 80-character lines from a reader other than a `StringReader`, with the
  default block size
- **THEN** every distinct `OriginalString` among the yielded lines is shorter than 42,500 characters

#### Scenario: Invalid block size
- **WHEN** `ReadLines(reader, 0)` or `ReadLines(reader, -1)` is called
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `blockSize` at the call, before enumeration
