# Design

## Context

See proposal.md for motivation and specs/stringlet-builder/spec.md for the requirements. Relevant current state:

- `Stringlet` is a `readonly struct` (source string, start, length) targeting netstandard2.0, net6.0, net8.0, net10.0
  and net11.0. On netstandard2.0, spans and `ArrayPool` come from `System.Memory`.
- `Internal/StringFactory.cs` creates strings with `string.Create` on net6+ and via a pooled buffer plus a copy on
  netstandard2.0. `CharBuffer` there is an internal growable stack/pool buffer.
- Public API is tracked per target in `src/Stringlet/PublicAPI/<tfm>/`.
- The embedded package compiles every `.cs` under `src/Stringlet`, and finds attribute polyfills by scanning for
  types outside the `Stringlets` namespace, so new files and polyfills flow into it without generator changes.
- ADR 0002: each member is as fast as its Microsoft counterpart, allocating no more. ADR 0003: newer BCL members are
  backported to older targets.

How `StringBuilder` is fast, which this design matches or beats:
- It stores text in a linked list of `char[]` chunks. Appends copy into the last chunk; a full chunk is followed by a
  new one sized to the builder's length, capped at 8,000 chars so chunks stay off the large object heap. Growth never
  copies existing text.
- `ToString()` calls the internal `FastAllocateString(Length)`, then walks the chunks and `Buffer.Memmove`s each into
  the string. That's one allocation and one copy of every character.
- On .NET 6+, interpolated appends write each hole straight into the chunk with `ISpanFormattable.TryFormat`.

## Goals / Non-Goals

**Goals:**
- Appending a long Stringlet costs a few field writes, independent of its length.
- `ToString()` does what `StringBuilder.ToString()` does: one exact-size allocation, one copy per stored piece, with no
  more pieces to copy than `StringBuilder` has chunks for the same short-append workload.
- A builder reused with `Clear()` allocates nothing but its results.

**Non-Goals:**
- Thread safety (`StringBuilder` has none).
- Matching `StringBuilder`'s `Capacity` numbers or its chunk boundaries in `GetChunks()`.
- A rope with balanced trees for fast mid-text edits. `Insert`, `Remove` and `Replace` are linear in the number of
  pieces, as `StringBuilder`'s are linear in its chunks.
- Changing `Stringlet.Concat`/`Join` to use the builder. They can adopt it later.

## Decisions

### 1. Storage: a segment list over references and pooled chunks
The builder holds a pooled array of segments: `(object Source, int Start, int Length)`. `Source` is either a `string`,
a referenced piece of someone else's text, or a `char[]` chunk the builder owns. Total length is kept in a field.

- Appending text longer than `CopyThreshold` adds a string segment. Nothing is copied.
- Shorter text, single characters, repeated characters and formatted values are copied into the current chunk. If the
  last segment ends exactly where the chunk's free space starts, it's extended instead of a new segment being added.
  So a run of short appends costs one segment, just as it costs `StringBuilder` one chunk.
- Chunks are rented from `ArrayPool<char>.Shared`. A full chunk is kept, because segments still point into it, and the
  next is rented at the builder's current length, between 16 and 8,000 chars as in `StringBuilder`. Growth never
  copies.
- `CopyThreshold` starts at 32 chars and is tuned in the benchmarks. A segment costs 16 bytes and a few nanoseconds in
  `ToString`, while copying 32 chars costs about the same, so below that size copying wins.

Alternatives: references only (simplest, but a million one-char appends would mean a million `Memmove` calls in
`ToString`); copying everything like `StringBuilder` (no gain beyond taking a Stringlet). These are the options the
user weighed before choosing the hybrid.

### 2. ToString: one allocation, one copy per segment
- net6+: `string.Create(Length, this, static (span, b) => b.CopyTo(span))`. This is the public front door to
  `FastAllocateString`, plus one delegate call. Each segment is copied with `Span.CopyTo`, which is `Buffer.Memmove`.
- netstandard2.0: `new string('\0', Length)`, then the segments are written into it through
  `MemoryMarshal.AsMemory(result.AsMemory()).Span`. This replaces `StringFactory`'s rent-copy-copy path with a single
  copy and needs no unsafe code (the library doesn't enable `AllowUnsafeBlocks`, so Stringlets.Embedded consumers don't
  have to either). It's safe because the string hasn't been published yet, and a non-empty `new string` is never
  interned or shared. Length 0 returns `string.Empty`.
- Shortcuts: a single string segment covering its whole source returns the source itself, and `ToStringlet()` over a
  single segment returns a Stringlet over that source. Neither allocates.
- `ToString(start, length)` copies only the overlapping parts of the segments.

### 3. Edits never touch sources, and stay segment-local
- **Indexer get:** walks segments by cumulative length. The segment last found is cached, so sequential loops are
  O(1) per step; `StringBuilder` does the same with its chunks.
- **Indexer set:** a write into a chunk segment changes the chunk in place. A write into a string segment copies a
  window of up to 256 chars around it into a chunk (`[left ref][copied window][right ref]`), so a loop writing
  neighbouring chars splits once per window instead of once per char.
- **Insert:** splits the segment at the index, appends the new text as usual (so long text is still referenced), then
  rotates the new segments into place. Segments before the insertion point are sealed so the append can't extend them.
- **Remove:** trims or splits the affected segments. **Length:** setting it lower truncates; setting it higher appends
  `'\0'` chars, like `StringBuilder`.
- **Replace(char, char):** writes into chunk segments in place. A string segment containing the char has the part from
  its first to its last match copied into a chunk and replaced there, rather than being split around every match.
- **Replace(string/Stringlet/span, …):** copies the range into a rented buffer and searches it with `IndexOf`, so
  matches spanning pieces are found. If anything matches, the segment list is rebuilt: unchanged runs are kept as
  sub-segments of the original pieces (still zero-copy), and the replacement is appended like any other text. A span
  `newValue` is copied first, since it may point into the builder's own chunks.

### 4. API shape and fidelity
- Overloads mirror `StringBuilder` on .NET 11, with ADR 0003 backports. `Stringlet` overloads sit beside the `string`
  ones. `[OverloadResolutionPriority]`, already polyfilled, settles ambiguity for `string` and string-literal
  arguments, as it does on `Stringlet`.
- Numeric and other primitive `Append`s use `TryFormat` into the chunk on net6+. On netstandard2.0 they format via
  `ToString(provider)` and copy, which is what `StringBuilder` does there.
- `AppendFormat` formats into a cached `[ThreadStatic]` `StringBuilder` (up to 4,096 chars kept) and copies the result,
  in a `finally`, so a `FormatException` leaves the same partial text `StringBuilder` would. Re-implementing the
  composite-format parser would risk subtle differences for no measurable gain.
- `Append(char*, int)` isn't mirrored: it needs unsafe code, which would force every Stringlets.Embedded consumer to
  enable `AllowUnsafeBlocks`. `Append(ReadOnlySpan<char>)` covers the same need. The surface test lists it as excluded.
- `MoveChunks(StringletBuilder)` (.NET 11) is mirrored on every target: the new builder takes over the segments and
  pooled chunks, and the source is left empty.
- `Replace` has `string` and `Stringlet` overloads with `[OverloadResolutionPriority(1)]` over the span ones, because a
  mixed call such as `Replace(stringlet, "x")` converts to both `(Stringlet, Stringlet)` and
  `(ReadOnlySpan<char>, ReadOnlySpan<char>)`.
- The interpolated-string handlers, `AppendInterpolatedStringHandler` for `StringletBuilder` and a matching handler for
  `ValueStringletBuilder`, are nested types like `StringBuilder`'s. A Stringlet hole becomes `Append(Stringlet)`, so a
  long hole is zero-copy. netstandard2.0 gets an internal `InterpolatedStringHandlerAttribute` and
  `InterpolatedStringHandlerArgumentAttribute` polyfill. The compiler matches these by name, so C# 10+ consumers get
  handler-based appends there too.
- `Equals(StringletBuilder)` compares content only, as .NET Core's `StringBuilder.Equals` does. The .NET Framework
  `StringBuilder` also compared capacity, which we don't mirror. `Equals(ReadOnlySpan<char>)` is mirrored too.
- Argument validation and exceptions copy `StringBuilder`'s parameter names. A model-based property test checks them.

### 5. Pool hygiene
- Segment arrays come from `ArrayPool<Segment>.Shared` and are returned with `clearArray: true`, so the pool never
  keeps a source string alive. Chunks come from `ArrayPool<char>.Shared` and are returned uncleared.
- `Clear()` returns every chunk but the current one and keeps the segment array (references cleared), so refilling
  costs nothing. `Dispose()` returns
  everything. A disposed builder starts again lazily on the next append.

### 6. ValueStringletBuilder copies
A `ref struct` can't stackalloc an array of segments that hold object references, so the zero-copy design doesn't fit
on the stack. `ValueStringletBuilder` is instead a contiguous `Span<char>`: it starts with the caller's buffer and
grows by renting double-size arrays and copying, the same design as the BCL's internal `ValueStringBuilder`. Edits are
in-place span operations. `ToString()` is one `new string(span)`. It has no `GetChunks` and no `MaxCapacity`. It suits
short-lived formatting where the result is small and the builder must not be allocated at all.

- Mutating members return `void`. Returning the builder would return a copy of the struct, so a chained call would
  update the copy and lose the caller's later writes.
- Span parameters are `scoped`, so callers can pass `stackalloc` spans and the builder can be passed by `ref` to
  helpers.
- Its interpolated-string handler is a plain struct that formats into its own pooled array, which the builder copies
  on commit. A handler working directly on the builder's buffer would have to hold the builder, and the compiler's
  ref-safety rules reject that whenever the builder is reached through a `ref` parameter, the usual way to pass a ref
  struct. The extra copy is the price of working in every context.

### 7. Tests and benchmarks
- **Fidelity:** a CsCheck model-based test generates operation sequences, with Stringlet arguments drawn from slices so
  both the zero-copy and copy paths run, applies them to `StringBuilder` and to each builder, and compares after every
  step. It runs on every test target. The NetStandard and Embedded suites link the same tests.
- **Allocations:** tests for reuse, `ToString`, `GetChunks` and stack-only `ValueStringletBuilder` use
  `Allocations.Measure`.
- **Benchmarks:** `BuilderBenchmarks` covers many short pieces, large slices, mixed text and numbers, interpolation,
  and `ToString` alone, with `[MemoryDiagnoser]`, on net10.0 and net11.0. The README table comes from these.

## Risks / Trade-offs

- [Referenced sources stay alive until `Clear`/`Dispose`; a builder holding one slice of a 100 MB string keeps the
  100 MB alive] → document it in the README and XML docs next to Stringlet's own retention note. `ToString()` gives an
  independent string.
- [Memory from `GetChunks()` or `ValueStringletBuilder.AsSpan()` used after `Clear`/`Dispose` may point at a reused
  pool buffer] → documented as only valid until the next modification. This is the same contract as
  `StringBuilder.GetChunks` and pooled buffers in general.
- [netstandard2.0 `ToString` writes into a fresh string through `MemoryMarshal.AsMemory`] → confined to one helper,
  only ever applied to a just-allocated non-empty string, and covered by tests on net48 and the NetStandard suite.
- [`ToString` with many medium segments (just above the threshold) does more `Memmove` calls than `StringBuilder`] →
  the threshold is tuned by benchmark. The "many short pieces" and "large slices" workloads bracket it, and the
  benchmarks include a medium-piece case to keep ADR 0002 honest.
- [The mirrored surface is large, so overload ambiguity with `string`/`Stringlet`/`ReadOnlySpan<char>`/`object` is
  likely] → reuse the overload priority approach and compile tests already used for Stringlet. Add a compile test that
  calls each overload with literals, strings, Stringlets, spans and `null`.
- [Using a builder after `Dispose` silently rents again] → intentional (spec: use after Dispose works). Documented.

## Migration Plan

Additive. No existing behaviour changes. Ships in the next minor version of `Stringlets` and `Stringlets.Embedded`.

## Open Questions

None. `CopyThreshold` stays at 32: in `BuilderThresholdBenchmarks` (100 pieces, append then `ToString`) referencing
and copying cost the same at 32 chars, and referencing is slightly faster from 48 chars upwards (1.45 vs 1.52 μs at 48,
2.80 vs 2.91 μs at 128).

Measured gaps, documented per ADR 0002 (net10.0, `BuilderBenchmarks`):
- `ToString()` over 1,000 × 40-char referenced slices takes 6.7 μs against `StringBuilder`'s 4.5 μs, because each
  referenced piece is its own copy. Append plus `ToString` for that shape is 11.2 μs against 10.3 μs (reused builders).
- A very short append costs 1–2 ns more than `StringBuilder.Append`, which checks only the free chunk space. The
  builder must also check that the last segment is the open chunk range. A cached flag would remove that check, but
  every edit path would have to clear it, and the risk of a stale flag corrupting text outweighs the gain.
