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
