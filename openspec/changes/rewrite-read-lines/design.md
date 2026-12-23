# Design

## Context

Today a `ReadLines(reader)` call builds three objects: `ReaderLineSequence`, which hands out `LineReaderEnumerator` once,
which owns a `LineBlockBuffer` holding a rented 32K-character array, the current block string and the position in it.
`ReadLinesAsync` wraps the same buffer in a compiler-generated async iterator (`ReadLinesCoreAsync`), which allocates
its state machine and goes through the iterator's `ValueTask` machinery on every line, even when the line is already in
the block. `TryNextLine` and `Publish` search with `ReadOnlySpan<char>.IndexOfAny`/`LastIndexOfAny`, which on .NET
Framework is the portable span (about twice the cost of reading the string, as measured for `netframework-fast-path`).

The reference pair (`StringletSplitReference.ReadLines*` at 8, 32 and 256 characters, through a `StringReader`) is
dominated by this fixed cost at 8 and 32; at 256 `ReadLines` is already level with `ReadLine` on .NET 8 and 10. All
source under `src/Stringlet` is also compiled into consumers by Stringlet.Embedded, so no unsafe code.

## Goals / Non-Goals

**Goals:**
- One allocation per synchronous call besides the block strings; no allocation per ready line in `ReadLinesAsync`.
- .NET Framework searches that read the string and array directly.
- Each step proven on its own by the `ReadLines`/`ReadLinesAsync` reference pairs only.

**Non-Goals:**
- Changing block sizes, the 32K default, or renting the array lazily or smaller for short inputs: the pool's rent is
  cheap next to the objects, and a smaller first block would change what "blocks of about `blockSize`" means.
- Reading a `StringReader`'s string without copying it (needs reflection or a type test that skips its position).
- `EnumerateLines` (round 1 already handled its .NET Framework path).

## Decisions

### D1. One class for the synchronous reader
`LineBlockBuffer` becomes a mutable struct, held as a field and called through `ref`, so its logic stays shared by the
synchronous and asynchronous readers. A new `LineReader : IEnumerable<Stringlet>, IEnumerator<Stringlet>` holds the
reader, the ownership flag, the block state and `Current`. For a caller's reader, `GetEnumerator` returns `this` the
first time and throws `InvalidOperationException` after that, as the single-enumeration rule requires; the block
array is rented on the first `MoveNext`, not at the call, so an unenumerated result rents nothing. For a path,
`FileLineSequence` stays and creates a `LineReader` that owns the opened file per enumeration (two objects, but the
file's own cost dwarfs them).

*Alternative:* a struct enumerator returned by a public type. Rejected: the members return `IEnumerable<Stringlet>`, and
changing that is a public API change.

### D2. A hand-written async enumerator
`AsyncLineReader : IAsyncEnumerable<Stringlet>, IAsyncEnumerator<Stringlet>`, the same single-enumeration rule.
`MoveNextAsync` loops: a line in the block returns `new ValueTask<bool>(true)`; at the end it returns `false`; when
data is needed it checks cancellation, calls `ReadAsync`, and if the returned `ValueTask<int>` is already completed
takes its result and continues; only a pending read goes to a private `async ValueTask<bool>` slow path, which awaits it
and continues the same loop. The method's token and the `GetAsyncEnumerator` token are combined as the compiler does
today: use whichever can be canceled, and create a linked source only when both can, disposed in `DisposeAsync`.
The path overloads keep their `async` wrapper around this reader, since opening the file already allocates far more.

*Alternative:* keep the compiler's iterator and cache its result. Rejected: the iterator's state machine and its
per-step `ValueTask` plumbing are exactly the cost being removed.

### D3. .NET Framework searches
Under `#if !NET6_0_OR_GREATER`, `TryNextLine` calls `block.IndexOfAny(s_lineEnds, start)` on the block string and
`Publish` scans the char array backwards for `'\r'`/`'\n'` with an indexer loop; .NET 6+ keeps the span searches.

### D4. One step at a time, measured narrowly
Each decision is its own commit, measured before the next starts, with only the pairs it can move:

| Step | Filter | Targets | Cases | About |
| --- | --- | --- | --- | --- |
| D1 | `*.StringletSplitReference.ReadLines_*` | net48, net8.0, net10.0 | 18 | 5 min |
| D2 | `*.StringletSplitReference.ReadLinesAsync_*` | net8.0, net10.0 | 12 | 3 min |
| D3 | `*.StringletSplitReference.ReadLines_*` | net48 | 6 | 2 min |

A step that does not help is reported with its numbers and reverted or kept at the user's choice. Whatever still trails
`string` at 8 and 32 characters once all three are in is reported before any explanation goes into `coverage.json`.

## Risks / Trade-offs

- [A mutable struct copied by accident loses state] → keep it in a field, call it only through `ref` locals, and mark
  nothing `readonly` that holds it; the short-read and cross-block tests catch a lost update.
- [The async rewrite gets cancellation or disposal subtly wrong] → the existing cancellation tests for both tokens stay
  green, plus a test that a canceled token stops a pending read and `DisposeAsync` returns the array once.
- [Returning `this` from `GetEnumerator` across threads] → same rule as today (the reference is swapped out on the first
  call); a second call throws whether or not the first is still running.
- [The gap at 8 characters cannot close: we must allocate a block string and an enumerator, `ReadLine` on a
  `StringReader` that spans the whole string returns that string] → that is the expected remainder; it is reported
  with numbers, then explained if the user agrees.
