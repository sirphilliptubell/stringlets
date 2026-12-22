# Design

## Context

The first full run of the benchmarks reference (2026-12-22, `docs/benchmarks-reference.md`) flagged 54 `Stringlet`
members. The review sorted them into four groups; this change fixes the first two and explains the rest.

- **A. Avoidable on every target** (causes found by reading the code; paths under `src/Stringlet/`):
  - Ordinal casing: `Internal/OrdinalCasing.cs` `ChangeWithTable` (lines 22–40) binary-searches the casing table for
    every character, ASCII included (`TableMap` → `MapBmp`, line 79); the single-character `ToUpper`/`ToLower`
    already short-circuit ASCII. 20–90× slower, 5.6 µs vs 61 ns at 256 characters.
  - New strings: `Internal/StringFactory.Create` (line 18) wraps the caller's state and delegate in a second tuple and
    a second delegate around `string.Create`, copying a 32–48 B state struct 3–4 times (`Insert`, `Remove`,
    `PadLeft`, `PadRight`, `Concat`, `Replace(char, char)`); on netstandard2.0 it fills a stack buffer and copies it
    again. `JoinCore` and `ConcatViews`/`ConcatSpans` (`Stringlet.Statics.cs`) rent a pooled array through
    `CharBuffer`, fill it, and copy it into a string, although the total length is known first.
  - Zeroed scratch: the library has no `SkipLocalsInit`, so `stackalloc char[256]` (512 B), `int[128]` and `int[64]`
    are zeroed on every call, whatever the input length (`ChangeCase`, `ReplaceLineEndings`, `Replace(string,
    string)`, `SplitArray.TryBuild`).
  - `ReplaceLineEndings`: `IndexOfNewlineChar` (`Stringlet.Transform.cs:484`) calls `IndexOfAny` with six characters
    once per line ending; above five values that is the probabilistic-map path, rebuilt on each call. The runtime
    uses a static `SearchValues<char>`.
  - `Replace` with `OrdinalIgnoreCase` goes through `CompareInfo.IndexOf(…, out matchLength)`; ordinal ignore-case
    matches always have the needle's length, so the vectorized span `IndexOf(…, OrdinalIgnoreCase)` does.
  - Culture casing (`ChangeCase`, `Stringlet.Transform.cs:536`): converts everything into a zeroed buffer, compares it
    back with `SequenceEqual`, then copies it into a string: three passes. `ToString(Casing)` already finds the first
    change and writes once (lines 575–585).
  - Split: `Split` → `EnumerateSplit` → `ToArray` → `SplitArray.TryBuild` copy a ~72 B enumerable and seven arguments
    through four calls; `CollectAnyChar` (`Internal/SplitArray.cs:246`) calls `IndexOfAny` once per piece where
    `CollectChar` (lines 204–229) already makes one vectorized pass; the regex form collects into a `List` and copies.
  - `EnumerateSplit`/`EnumerateBetween`: ~100 B and ~80 B enumerators built from the enumerable field by field;
    `MoveNext` writes through `out _current`, which keeps its fields in memory.
  - `ReadLines`/`ReadLinesAsync`: three objects per call (`ReaderLineSequence`, `LineReaderEnumerator`,
    `LineBlockBuffer`), a rented 32K-character block, and the compiler's async iterator even when a line is ready.
  - `GetLineIndex`/`GetLinePosition` (`Stringlet.Navigation.cs:104`): one `IndexOfAny('\r', '\n')` call per line.
  - `EnumerateRunes` (`Stringlet.Interop.cs:69`): rebuilds a span and calls `Rune.DecodeFromUtf16` for every
    character, including the common non-surrogate case.
  - `GetEnumerator` on .NET 8 (`Stringlet.cs:460`): `_value![_index]` keeps its bounds check; .NET 10's JIT removes it.
  - `IsNullOrWhiteSpace` on .NET 8 (`Stringlet.cs:383`): the same loop as the runtime's; the gap is codegen.
- **B. Avoidable on .NET Framework**: the netstandard2.0 build reads through System.Memory's portable span, about
  twice the cost of the string indexer (measured for netframework-fast-path), while `string` already offers
  offset-and-length overloads: `IndexOf(char, int, int)`, `IndexOf(string, int, int, StringComparison)`,
  `LastIndexOf`, `IndexOfAny(char[], int, int)`, `string.CompareOrdinal(a, ia, b, ib, n)`, `CopyTo`,
  `ToCharArray(int, int)`, `Encoding.GetByteCount(char[]…)`/`GetBytes(string, int, int, byte[], int)`. `Normalize`
  and `IsNormalized` call the OS even for ASCII text, which `string` returns at once.
- **C. Platform-bound**: culture-aware comparison and casing on .NET Framework need a string; no .NET normalizes a
  span; `string.Format` needs its format as a string. `Compare`, `CompareTo` and `Format` are explained already.
- **D. Noise**: one- or two-cell flags of 2–7 ns on .NET 8, re-run separately on 2026-12-22.

`AllowUnsafeBlocks` is false (`Stringlet.csproj`) and stays false: Stringlets.Embedded compiles this source into its
users' projects (decision D1 of netframework-fast-path).

## Goals / Non-Goals

**Goals:**
- Every group A and B member meets the reference's bar (not slower by more than 10% and 2 ns beyond the error, no
  extra allocation) on .NET Framework 4.8, .NET 8 and .NET 10, or gets an explanation naming what remains.
- Identical results, exceptions and culture behavior; no public API change.

**Non-Goals:**
- `SkipLocalsInit` or any unsafe code.
- net6.0 and net11.0 tuning (not measured), and the types the reference does not cover yet.
- Beating `string` where a member is already within the margins.

## Decisions

### D1. Write once, straight into the result
Members that build a string use `string.Create` with one static lambda and the state they need (NET6+), or
`string.Concat(ReadOnlySpan<char>, …)` for two to four pieces (`Concat`, `Insert`, `Remove`; NETCOREAPP3_0+).
`StringFactory.Create` keeps its signature for callers off the hot path but drops the second wrapper on NET6+.
`Join`, `Concat` of many views and `Replace(string, string)` compute the length first and fill the new string
directly, instead of renting a pooled buffer and copying.
- **Rejected: `[module: SkipLocalsInit]`.** Removes the zeroing everywhere in one line, but needs
  `AllowUnsafeBlocks`, which every Stringlets.Embedded consumer would inherit.
- Where a scratch buffer stays, `stackalloc` is sized to the data (`stackalloc char[length]` when `length` is at most
  the stack limit) rather than a fixed 256, so zeroing costs what the data costs.

### D2. ASCII fast paths before tables
`OrdinalCasing.ChangeWithTable` copies runs of ASCII with `Ascii.ToUpper`/`ToLower` (NET8+) or an inline
`c < 0x80` branch (older targets), and only sends non-ASCII characters through the table. `Normalize`/`IsNormalized`
return at once for all-ASCII text (ASCII is already in every normalization form), as `string` does.

### D3. Reuse the vectorized searches `string` uses
`static readonly SearchValues<char>` for the newline set (NET8+); span `IndexOf(…, OrdinalIgnoreCase)` for ordinal
ignore-case `Replace`; `CollectAnyChar` gets the one-pass form `CollectChar` already has; line counting checks for
`'\r'` once and then uses `Count('\n')` and `LastIndexOf('\n')` (NET8+).

### D4. Smaller enumerators
`EnumerateSplit`, `EnumerateBetween` and `EnumerateRunes` carry only the fields their mode needs and return through a
local; `EnumerateRunes` takes `new Rune(c)` for non-surrogates. `ReadLines` folds its three objects into one class that
is its own enumerator; `ReadLinesAsync` hand-writes `IAsyncEnumerator<Stringlet>` and returns a completed
`ValueTask<bool>` when the next line is already in the block. `Split(char)` calls `SplitArray` directly.

### D5. On .NET Framework, call `string`'s offset overloads
In the netstandard2.0 build, members with a single view and a matching `string` overload call it on `_value` with
`_start` and `_length`, as the netframework-fast-path change did for hashing and trimming. The span path stays for
.NET Core runtimes running the netstandard2.0 build when it is faster there (`DictionaryHashing.RuntimeHashes` tells
them apart), and for span inputs.

### D6. Prove each fix by the reference, member by member
Each group of fixes is committed, then re-run with `run --filter` for its pairs on all three targets (about 15 s per
case; ask before any run over 15 minutes). A fix that does not clear its flag is reported, not explained away.
Behavior is held by the existing suites plus a property test per fast path comparing it with the general path on random
input, including non-ASCII, surrogates and lengths around the stack limit.

## Risks / Trade-offs

- [Fast paths diverge from the general path] → property tests per fast path (D6); the shared suite runs on every
  target, including net48 as a 32-bit process in CI.
- [`string.Concat(ReadOnlySpan…)` and `SearchValues` differ by target] → kept behind the existing `#if` symbols;
  netstandard2.0 keeps its current code where no better API exists there.
- [Some flags may be noise] → group D was re-run before this change; a member still flagged after its fix is re-run
  once more before it is reported.
- [Long runs] → about 40 members × 3 targets; done in four batches of 15–40 minutes, each after its commit.

## Migration Plan

None: no API or behavior change. Released as a minor version.
