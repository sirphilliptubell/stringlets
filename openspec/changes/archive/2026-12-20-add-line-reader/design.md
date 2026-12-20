# Design

## Context

- **What exists.** `Stringlet.EnumerateLines()` splits text already in memory. It ends lines at CR, LF, CRLF, NEL, LS,
  PS and FF, and yields a final empty line after a trailing terminator, matching `MemoryExtensions.EnumerateLines`.
  There is nothing for reading from a `TextReader` or a file.
- **What callers use instead.** `File.ReadLines` and `TextReader.ReadLine()` end lines at CR, LF and CRLF only, and
  don't yield an empty line after a trailing terminator. On .NET Core, `StreamReader.ReadLine` searches its char buffer
  with a vectorized `IndexOfAny` and creates one string per line. Strings can't be written after they are created
  without unsafe code (which the library doesn't allow; `AllowUnsafeBlocks` is false), so characters have to land in a
  `char[]` first and then be copied into a string, as `ReadLine` also does.
- **Large object heap.** Objects of 85,000 bytes or more are allocated on the LOH, which is collected only with gen 2.
  A string of n characters takes about 2n + 22 bytes, so the limit is about 42,489 characters.
- **Dependencies (ADR 0001).** `IAsyncEnumerable<T>` is in the BCL from .NET Core 3.0. On netstandard2.0 it needs the
  Microsoft package `Microsoft.Bcl.AsyncInterfaces`, which ADR 0001 would allow, but which every netstandard2.0
  consumer and every `Stringlet.Embedded` user would then get.
- **Requirements** are in `specs/line-reading/spec.md`.

## Goals / Non-Goals

**Goals:**
- Exactly `ReadLine`'s lines, on every target and for any read pattern.
- One string per block, with each block string off the LOH by default.
- At least as fast as `File.ReadLines`, with fewer bytes allocated.

**Non-Goals:**
- Fewer total bytes than the text itself: the characters still have to live in strings.
- Decoding bytes ourselves: `StreamReader` stays responsible for encodings and BOM detection.
- A public reader type; the result is a plain `IEnumerable<Stringlet>` or `IAsyncEnumerable<Stringlet>`.

## Decisions

### D1. Block algorithm: read into a char buffer, publish complete lines as one string
An internal `BlockLineReader` owns a `char[]` buffer (from `ArrayPool<char>.Shared`, returned on dispose):
1. Fill the buffer from the reader, calling `Read` until the buffer is full or `Read` returns 0, so short reads don't
   produce small blocks.
2. Find the last terminator in the filled part. A CR in the last position doesn't count yet, because an LF may follow
   in the next read; at end of input it does.
3. Create one string from the buffer up to and including that terminator. Scan it forward with `IndexOfAny('\r',
   '\n')` and yield each line as a view, skipping the LF of a CRLF.
4. Move the remaining partial line to the front of the buffer and continue from 1.
5. If the buffer is full and holds no complete line, double the buffer and keep reading. At end of input, the
   remaining characters become the last line, unless there are none.

Alternatives considered:
- **One string per `Read` call, joining lines that straddle two strings:** needs a copy for every straddling line, and
  produces tiny blocks with readers that return few characters per call.
- **`string.Create` and reading straight into the string's memory:** the string's length has to be known before
  reading, and `Read` can return fewer characters. Writing into a string after creation needs unsafe code.
- **Yield lines from the whole buffer and keep the partial line in the same string:** a string can't grow, so the
  partial line would have to be copied anyway.

The extra copy from the buffer into the string is one sequential memcpy per block, small next to decoding.

### D2. Default block size: 32,768 characters
32,768 characters make a string of about 64 KB, under the LOH limit with room to spare, while making allocation per
block negligible. The buffer grows only for a line longer than the block, and only that block's string can then reach
the LOH. Benchmarks in task 5 also run 8K and 16K; if one of them is faster on both inputs, it becomes the default.
The block size overload validates `blockSize > 0`.

### D3. Exactly `ReadLine`'s line rules, not `EnumerateLines`'s
These methods replace `ReadLine` and `File.ReadLines`, so they keep their rules (CR, LF, CRLF; no extra empty line
after a trailing terminator). That makes behavior differential-testable against `ReadLine` on every runtime. The
README says how this differs from `EnumerateLines()`.
- **Rejected: `EnumerateLines()`'s rules.** They would make `foreach (var line in Stringlet.ReadLines(path))` give
  different lines from `File.ReadLines(path)` for files with form feeds or a trailing newline, which is the
  replacement this feature exists for.

### D4. API surface on `Stringlet`, no new public types
```csharp
public static IEnumerable<Stringlet> ReadLines(TextReader reader);
public static IEnumerable<Stringlet> ReadLines(TextReader reader, int blockSize);
public static IEnumerable<Stringlet> ReadLines(string path);
public static IEnumerable<Stringlet> ReadLines(string path, Encoding encoding);
#if NET6_0_OR_GREATER
public static IAsyncEnumerable<Stringlet> ReadLinesAsync(TextReader reader, CancellationToken cancellationToken = default);
public static IAsyncEnumerable<Stringlet> ReadLinesAsync(TextReader reader, int blockSize, CancellationToken cancellationToken = default);
public static IAsyncEnumerable<Stringlet> ReadLinesAsync(string path, CancellationToken cancellationToken = default);
public static IAsyncEnumerable<Stringlet> ReadLinesAsync(string path, Encoding encoding, CancellationToken cancellationToken = default);
#endif
```
- **Static members on `Stringlet`** follow `File.ReadLines` and keep everything discoverable from the type users
  already have. An extension `reader.ReadStringletLines()` was considered; it can be added later if wanted.
- **Interface return types** rather than a struct enumerable: the interface call per line (about 2 ns) is negligible
  next to reading and decoding, and it avoids new public types and the embedding generator's type list.
- **Eager validation:** the public methods validate and then return an internal enumerable class (not a C# iterator
  method), so argument exceptions come at the call, as with `File.ReadLines`.
- **Encoding defaults:** the path overloads open a `StreamReader` the same way `File.ReadLines` does: UTF-8 by default
  with BOM detection on, `FileShare.Read`, and `FileOptions.SequentialScan` (and `Asynchronous` for async).

### D5. Ownership and enumeration
- **`TextReader` overloads:** the caller owns the reader, and the sequence can be enumerated once (a second
  `GetEnumerator` throws `InvalidOperationException`), because a reader can't be rewound. The enumerator's `Dispose`
  returns the pooled buffer but leaves the reader open.
- **Path overloads:** each `GetEnumerator` opens its own `StreamReader` and its `Dispose` closes it, so enumerating
  twice reads the file twice, like `File.ReadLines`.

### D6. Async only on net6.0 and later builds
`ReadLinesAsync` uses `TextReader.ReadAsync(Memory<char>, CancellationToken)` and an `async IAsyncEnumerable` with
`[EnumeratorCancellation]` to combine both tokens.
- **Rejected: netstandard2.0 support through `Microsoft.Bcl.AsyncInterfaces`.** It would add a dependency to every
  netstandard2.0 consumer for one feature, and `Stringlet.Embedded` would need a new missing-package diagnostic like
  STRINGLET103. netstandard2.0 consumers on .NET Core 3.0+ runtimes already get the net6.0+ builds when they target
  those runtimes. It can be revisited if someone asks.
- Validation is eager here too: the public method validates, then calls the private async iterator.
- The async and sync readers share the block logic (D1). Only the "fill the buffer" step differs.

### D7. Scanning
Within a block, lines are found with `IndexOfAny('\r', '\n')` on the remaining span, which is vectorized on every
target that has `System.Memory`. The last-terminator search in step 2 of D1 uses `LastIndexOfAny('\r', '\n')`.

## Risks / Trade-offs

- **[Retention]** A kept line holds its whole block (about 64 KB) alive, where `ReadLine` would have kept only the line.
  → The XML docs and README say so and point to `Detach()`, `Detach(threshold)` and `StringletPool` for lines that are
  stored. The block size overload lets callers make blocks smaller.
- **[Smaller gain than one might expect]** Bytes allocated fall only by the per-string overhead.
  → The README shows bytes and time honestly; the benchmark gate (task 5) requires being at least as fast as
  `File.ReadLines` with fewer bytes allocated, otherwise implementation pauses and reports.
- **[Lines longer than the block]** A huge line (a minified JSON file) doubles the buffer until it fits, and that
  block's string may land on the LOH.
  → Same memory cost as `ReadLine`, which builds the same string. The buffer goes back to the pool at the end.
- **[Different rules from `EnumerateLines()`]** Two "lines" APIs on one type with different terminators may surprise
  users.
  → XML docs on both say which terminators they use, and the README calls out the difference.
- **[Pooled buffer and early exit]** If the enumerator isn't disposed (manual `MoveNext` without `Dispose`), the buffer
  isn't returned to the pool.
  → The pool just allocates a new one later; `foreach` always disposes.

## Migration Plan

Additive. Nothing changes for existing callers. The README workloads stay on `ReadAllText` so their numbers remain
comparable; the line-reading benchmarks are separate.

## Measured performance

`LineReadingBenchmarks`, medium job, .NET 10, Ryzen 7 2700X (time, then allocated):

| Method | moby-dick | log |
|---|---:|---:|
| `File.ReadLines` | 2.34 ms, 2.74 MB | 26.0 ms, 36.7 MB |
| `ReadAllText` + `EnumerateLines` | 4.15 ms, 4.68 MB | 51.0 ms, 64.6 MB |
| `Stringlet.ReadLines` (32K default) | 2.02 ms, 2.33 MB | 22.9 ms, 32.2 MB |
| `Stringlet.ReadLines`, 8K blocks | 2.09 ms, 2.34 MB | 23.0 ms, 32.3 MB |
| `Stringlet.ReadLines`, 16K blocks | 2.03 ms, 2.33 MB | 23.5 ms, 32.2 MB |
| `File.ReadLinesAsync` | 8.10 ms, 4.31 MB | 108.0 ms, 51.2 MB |
| `Stringlet.ReadLinesAsync` | 7.56 ms, 2.34 MB | 100.4 ms, 32.3 MB |

The gate holds on both inputs (0.86× and 0.88× the time, 0.85× and 0.88× the bytes). Neither smaller block size is
faster on both inputs, so the default stays at 32,768 (D2). The byte saving is below the proposal's first estimate,
which assumed a larger per-string overhead relative to the line length.

