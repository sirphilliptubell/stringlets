# Design

## Context

- `Stringlet` is `{ string? _value; int _start; int _length }`, 16 bytes. The existing `ToUpper*`/`ToLower*` methods
  (`Stringlet.Transform.cs`, `ChangeCase`) behave differently by target:
  - **net6+:** convert into a stackalloc'd or rented scratch buffer, compare it with the source, then copy it into
    `new string(buffer)`.
  - **netstandard2.0:** call `ToString()` and then `TextInfo.ToUpper(string)`, which allocates twice for a slice.
- `StringletBuilder` keeps a pooled `BuilderSegment[]`. A segment points either at a referenced string (pieces of at
  least `CopyThreshold` = 32 chars) or at a range of a pooled `char[]` chunk. `GetAppendSpan(minimum)` and
  `CommitAppend(written)` already let formatting code write straight into the current chunk. `Insert` wraps an append
  in `BeginInsert`/`EndInsert`.
- `ValueStringletBuilder` copies everything into one `Span<char>` (stackalloc'd or rented). `OpenGap(index, count)`
  makes room for inserts.
- Size limit: per the earlier discussion, `Stringlet` stays at 16 bytes. 24 bytes would push it past the
  two-register pass/return limit on SysV x64 and ARM64.

## Goals / Non-Goals

**Goals:**
- One shared conversion core used by `Stringlet`, both builders, and (as a follow-up) the existing `ToUpper*`/`ToLower*`.
- `ToString(Casing)`: one allocation at most, and none when a whole-string view is already in the requested case.
- Builder casing appends never create an intermediate string.

**Non-Goals:**
- Changing the existing `ToUpper*`/`ToLower*` methods' public behaviour. Their implementation may switch to the new
  core if benchmarks show a gain.
- Deferred or lazy casing, or any per-segment casing metadata in the builder.

## Decisions

### D1. `Casing` is a byte enum, not flags
Casing values are mutually exclusive, so a flags enum would allow meaningless combinations such as `Upper | Lower`.
`byte` keeps the parameter small. Members can be added later without breaking callers. The name `To` was considered
and rejected: it is too generic for a public type, and no non-casing transform fits the "same length, no parameters"
mould that a value of this enum could represent.

### D2. Scan for the first change, then convert in a single pass (`CasingCore`)
A new internal static class provides two methods:
- `int IndexOfFirstChange(ReadOnlySpan<char> source, Casing casing, TextInfo? textInfo)`
- `void Convert(ReadOnlySpan<char> source, Span<char> destination, Casing casing, TextInfo? textInfo)`

`ToString(Casing)` works like this:
1. Validate `casing`.
2. Resolve the `TextInfo` once: `CurrentCulture` for `Upper`/`Lower`, invariant for the invariant values, none for
   ASCII.
3. Call `IndexOfFirstChange`. If it returns -1, fall back to plain `ToString()`. For a whole-string view that returns
   the original string, with no allocation.
4. Otherwise allocate once with `string.Create`. On netstandard2.0, use `new string('\0', n)` filled through
   `MemoryMarshal.AsMemory`, the same trick `StringletBuilder.ToString` uses. Copy the unchanged prefix, then
   `Convert` the rest.

This mirrors what the BCL's `TextInfo.ChangeCase` does internally.

How `IndexOfFirstChange` scans:
- **ASCII values:** a vectorized search for the range `a`–`z` (or `A`–`Z`). On net8+ this uses `IndexOfAnyInRange`;
  on older targets, a scalar loop.
- **Culture values:** an ASCII-run fast path first, then a per-char `TextInfo.ToUpper(char)` comparison for BMP chars.
  A surrogate counts as "may change": the scan stops there, and the conversion then runs over the rest.

*Alternative considered: delegate whole-string views to `TextInfo.ToUpper(string)`.* .NET Core returns the same
instance when nothing changes. .NET Framework does not, so this alone wouldn't meet the spec on netstandard2.0
consumers. It remains a possible fast path behind `#if NET6_0_OR_GREATER` if benchmarks favour it.

### D3. Conversion per target
- **net6+:**
  - Culture and invariant values: `MemoryExtensions.ToUpper/ToLower(source, destination, culture)` and the
    invariant variants. These handle surrogate pairs exactly like `string.ToUpper*`.
  - ASCII values: on net8+, `System.Text.Ascii.ToUpper/ToLower` would also convert non-ASCII chars, so it can't be
    used directly. Instead, use a vectorized loop over `a`–`z` with `char & ~0x20` (and `| 0x20` for lowercase),
    leaving non-ASCII chars as they are. A scalar loop is the fallback.
- **netstandard2.0:**
  - Per-char `TextInfo.ToUpper(char)` for BMP chars.
  - If the region to convert contains a surrogate, fall back to `textInfo.ToUpper(source.Slice(i).ToString())`
    copied into the destination. That costs one extra temporary string, only in that rare case, and keeps results
    identical to the BCL on .NET Framework and Core.
  - Code compiled below net8, including embedded copies built for netstandard2.1 consumers, avoids
    `System.Text.Ascii` and `Unsafe` (`NET8_0_OR_GREATER` guards), as the builder already does.

### D4. Builders convert at append time and store no casing state
`StringletBuilder.Append(value, casing)` works like this:
- `Unchanged` → `Append(value)`, so the zero-copy path is unchanged.
- Otherwise, validate `casing`; empty input returns at once.
- `Span<char> dst = GetAppendSpan(n)`, then `CasingCore.Convert(value.AsSpan(), dst, ...)`, then `CommitAppend(n)`.
  Short and long pieces take the same path, because the conversion is the copy.
- `Insert(index, value, casing)` reuses this inside `BeginInsert`/`EndInsert`, like `Insert(Stringlet)`.

`ValueStringletBuilder` grows if needed and converts straight into `_chars[_pos..]`. Inserts convert into the slot
`OpenGap` returns. Strings are immutable, so the source can never overlap the builder's buffer, and no overlap
handling is needed. This is unlike `InsertSpan`.

*Alternatives considered:*
- A parallel `Casing[]` array alongside `_segments`, allocated only when needed. Every reading member (indexer,
  `Equals`, `CopyTo`, `Replace`, `GetChunks`, `ToStringlet`, `MakeWritable`) would need a casing-aware path, and
  `GetChunks` can't express pending casing at all. The array would also have to stay in sync through
  insert/split/remove/`MoveChunks`. Culture values would read the wrong culture at `ToString` time. Rejected.
- Packing casing into spare high bits of `BuilderSegment.Length`. Smaller, but it has the same reader problem.
  Deferred as a possible later optimization.

The cost of applying the conversion at append time: a long piece with a non-`Unchanged` value is copied into a chunk
instead of referenced. Its chars are copied once more at `ToString`. The conversion pass itself, the expensive part,
runs only once either way.

*Possible refinement:* when `IndexOfFirstChange` returns -1 for a long piece, append it by reference. The text is
identical, so this is invisible to callers. The decision to adopt it is left to benchmarks, because it costs a scan
before every convert.

### D5. Overloads and binding
New overloads:
- `Append(Stringlet, Casing)` and `Append(string?, Casing)`
- `Insert(int, Stringlet, Casing)` and `Insert(int, string?, Casing)`

`(…, int)` overloads (`Insert(int, string?, int count)`, `Insert(int, Stringlet, int count)`) win for `int` arguments,
including literal `0`, because an identity conversion beats the literal-0-to-enum conversion. Overload tests pin this
down.

`Append(s, 0)` has no `int` competitor, so it silently binds to `Casing.Unchanged`. That is harmless: it does the same
thing as `Append(s)`. This trade-off is accepted and documented.

## Risks / Trade-offs

- [Per-char `TextInfo` scan differs from span conversion on some chars] → The scan only decides where to start
  converting. The conversion always runs on the full remaining span, so a wrong "unchanged" answer is the only real
  risk. Fidelity tests over all BMP chars plus random surrogate strings check, for each target framework, that
  `ToString(casing)` equals the BCL `string` method.
- [netstandard2.0 results on .NET Framework (NLS) vs Core (ICU)] → Results are defined as "same as `string.ToUpper*`
  on the running runtime". Tests compare at run time, not against fixed tables.
- [`Upper`/`Lower` look culture-safe but aren't (Turkish i)] → The XML docs point readers to the invariant and ASCII
  values for identifiers and protocols.
- [Long cased pieces lose zero-copy] → The spec states this. The benchmarks quantify it, and D4's refinement remains
  available.
- [Measured: `ToString(Casing)` trails `string.ToUpperInvariant()` on pure-ASCII text (37 vs 22 ns at 16 chars,
  793 vs 739 ns at 4,096) and costs ~3 ns more than the two-step `ToUpperInvariant().ToString()` at 16 chars] →
  Accepted: it beats the two-step from 256 chars up and ties the BCL on mixed text. The first benchmark run exposed
  a scan that read all-ASCII text twice (1.6 µs at 4,096 chars). It now makes one `SearchValues` pass, and the
  ASCII conversion relies on `Ascii.ToUpper`/`ToLower` stopping at non-ASCII. Numbers are in the README.
- [Public API growth on both builders] → PublicAPI analyzer files are updated, and surface tests list the new members.

## Migration Plan

The change only adds members. No migration is needed, and rollback means removing the new members before release.
