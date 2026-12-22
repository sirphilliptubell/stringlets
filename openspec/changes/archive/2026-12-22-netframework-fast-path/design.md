# Design

## Context

- The netstandard2.0 build gets `ReadOnlySpan<char>` from System.Memory. On .NET Framework that span is the portable
  implementation: each indexer read checks bounds against a stored length and reads through an object reference plus
  a byte offset, and the JIT has no special handling for it. On .NET Core runtimes (where the same build can also run)
  spans are the runtime's own and are fast.
- Measured on .NET Framework 4.8, one pass over 66k Moby-Dick words / 14k lines of C# (scratch harness
  `Y:\stringlets-scratch\hashprobe`, BenchmarkDotNet, 10 iterations):

  | Operation | span today | string indexer | pointer (reference only) | `string` counterpart |
  |---|---:|---:|---:|---:|
  | fast ordinal hash, words / lines | 910 / 665 µs | 421 / 394 µs | 452 / 317 µs | 423 / 351 µs |
  | ordinal equality, words / lines | 513 / 230 µs | 413 / 430 µs | – | 327 / 221 µs |
  | `Trim()`, words / lines | 444 / 539 µs | 250 / 491 µs | – | 233 / 625 µs |
  | `StringletDictionary` lookup vs `Dictionary<string>` | 2,685 vs 1,436 µs (words), 1,303 vs 789 µs (lines) | | | |

  `string.CompareOrdinal(strA, indexA, strB, indexB, length)` measured 467–684 µs for equality: slower than both,
  because it validates arguments and computes an ordering.
- Where the per-character reads are today (all behind `#if !NET6_0_OR_GREATER` or shared with it):
  - `Internal/DictionaryHashing.cs`: `FastOrdinal` (reads `uint` pairs through `MemoryMarshal.Cast`), `FastIgnoreCase`,
    `FastUpperInvariant` and `EqualsUpperInvariant` (.NET Framework ignore-case), and `Equal` (`SequenceEqual`).
  - `StringletDictionary.cs`: every Stringlet-keyed member calls `FindEntry(key.AsSpan())` or `TryInsert`, which hash
    and compare spans. Entries store their key as a `Stringlet`, so both sides of a comparison have a string.
  - `Internal/StringletHashing.cs`: `Legacy64` / `Legacy32`, the .NET Framework hash ports behind
    `Stringlet.GetHashCode()`, read through `At(span, i)`, a bounds-checked helper over the span indexer.
  - `StringletPool.cs`: `SeededHash`, `Equal` and `EqualsUpperInvariant` over spans; stored values are strings.
  - `Stringlet.Transform.cs`: `TrimWhiteSpace`, `TrimChar`, `TrimAny` over `AsSpan()`.
  - Other loops found by searching for `span[i]`: `Stringlet.cs:388` (whitespace check), `Stringlet.Split.cs:514,541`,
    `Internal/SplitArray.cs:233,262`, `Internal/CasingCore.cs`, `StringletBuilder.Edit.cs`, `ValueStringletBuilder.cs`.
- `AllowUnsafeBlocks` is false in `Stringlet.csproj`, and Stringlets.Embedded compiles this source into consumers'
  projects, so unsafe code would impose a setting on every embedding library.
- `DictionaryHashing.RuntimeHashes` (and `StringletHashing.HasRuntimeSpanHashes`) already tell, once per process,
  whether the netstandard2.0 build is running on a .NET Core runtime.

## Goals / Non-Goals

**Goals:**
- Every hash keeps its exact value: the string path and the span path of the same algorithm return the same number for
  the same characters, so a key added as a Stringlet is found by a span lookup and the reverse.
- Each converted operation on .NET Framework is no slower than today on any measured input, including long keys.

**Non-Goals:**
- Changing net6.0 and later builds.
- Matching the pointer version's speed. It is the ceiling measured above, not a target; safe code is a hard
  constraint.
- Speeding up span overloads (`TryGetValue(ReadOnlySpan<char>)`, `ContainsKey(ReadOnlySpan<char>)`,
  `StringletPool.GetOrAdd(ReadOnlySpan<char>)`): they have no string to read.
- The randomized hash (SipHash, used only after flooding is detected).

## Decisions

### D1. Read the view's string with the string indexer, in safe code
Where an operation has a `Stringlet`, its netstandard2.0 code reads `value[start + i]` from the underlying string.
The string indexer is an intrinsic on .NET Framework and costs about half a portable span read.
- **Rejected: pointers (`fixed`)**. Up to 20% faster on long keys, but they need `AllowUnsafeBlocks`, which every
  Stringlets.Embedded consumer would then have to set.
- **Rejected: `MemoryMarshal.GetReference` + `Unsafe.Add`**. Safe to compile, but on .NET Framework it measured
  430–680 µs, between the span and the indexer, and adds a dependency on how System.Runtime.CompilerServices.Unsafe
  behaves on each runtime.
- **Rejected: P/Invoke** (`DllImport` or `LibraryImport`). The runtime's own string hash is an internal call, not an
  export; exported routines such as `memcmp` cost 10–30 ns per transition, more than hashing a short key;
  `LibraryImport` does not exist for .NET Framework; and native imports would be Windows-only and would appear in
  embedding consumers' assemblies.

### D2. Hash pairs of characters from the string, keeping the algorithm
The fast ordinal hash today reads the slice as `uint` pairs (`MemoryMarshal.Cast<char, uint>`), with the first
character in the low 16 bits. The string path builds each pair as `value[i] | (uint)value[i + 1] << 16`, in the same
order and with the same tail handling, so its results equal the span path's on every input. The legacy ports
(`Legacy64`, `Legacy32`) keep their exact structure, including stopping at the first `'\0'` and reading the virtual
terminator, but read from the string with an explicit range check instead of `At(span, i)`.
- A test hashes random slices (including odd lengths, length 0–3, and embedded `'\0'`) through both paths and
  requires identical values; for the legacy ports it also requires equality with `string.GetHashCode()` on .NET
  Framework, as `Verify` already does at startup.

### D3. Split equality by length
Ordinal key equality uses an indexer loop when the length is below a cutoff and span `SequenceEqual` at or above it.
`SequenceEqual` is vectorized even in System.Memory, so it wins on long keys (230 vs 430 µs on lines); the indexer
avoids its fixed setup cost on short ones (413 vs 513 µs on words). The cutoff starts at 16 characters and is set by
a benchmark sweep (8, 12, 16, 24, 32) during implementation; it is a private constant. Lengths are compared first, as
today.

### D4. Keep span code where the netstandard2.0 build runs on .NET Core
Each converted method branches on the existing once-per-process flag (`DictionaryHashing.RuntimeHashes` or
`StringletHashing.HasRuntimeSpanHashes`). It is a `static readonly bool`, so the JIT treats it as a constant after
tiering. On .NET Core runtimes the span code stays, because there it is as fast as or faster than the indexer
(269 vs 323 µs on lines on .NET 10). The branch costs nothing measurable on .NET Framework, where it is also fixed.

### D5. Route Stringlet-keyed dictionary and pool members to string-aware internals
`StringletDictionary<TValue>` gains private `FindEntry(Stringlet)` and a string-aware path in `TryInsert`, used by
every member that takes a `Stringlet`, under `#if !NET6_0_OR_GREATER`. Entry keys are Stringlets, so equality reads
both strings. `StringletPool.GetOrAdd(Stringlet)` and `TryGetValue(Stringlet)` do the same against stored strings.
The span overloads are unchanged and keep calling the span path, which D2 guarantees hashes identically.

### D6. Audit by measurement, not by pattern
The remaining `span[i]` loops are converted only where a benchmark on .NET Framework shows at least a 10% gain on a
realistic input; each conversion gets the same equivalence test against the span version. Loops that run once per
call over a few characters are left alone. The audit's outcome is listed in the task notes, converted or not.

## Risks / Trade-offs

- [Two code paths per algorithm can drift, and a key added one way would not be found the other way] → D2's
  equivalence test runs on the netstandard2.0 build on both net48 and net10.0 (`Stringlet.Tests` and
  `Stringlet.Tests.NetStandard`), and the dictionary tests add keys as Stringlets and look them up as spans and the
  reverse.
- [The equality cutoff is tuned on one machine] → It only chooses between two correct implementations; a poor cutoff
  costs some speed, never correctness. The sweep is recorded in `docs/benchmarks.md` with the hardware.
- [The 1.5× bound in the spec could fail on short-key lookups, where per-lookup overhead such as `AsSpan` creation and
  bucket arithmetic dominates] → The prototype measures lookups end to end before the bound is committed; if it
  cannot be met, the spec's factor is revised in this change, with the measurement, before archive. Outcome: every row met
  it. Slice hashing first measured 1.64 / 1.57; the cause was not the per-character reads but about 7 ns per call of
  dispatch: `StringletHashing` had a static constructor, so the strategy field was read behind an initialization
  check, plus a `switch`. Field initializers and a direct check for the 64-bit port brought it to 1.00 / 1.36.
  Pointers (`fixed`) measured 1.03 / 1.12 and `Unsafe.Add` 1.63 / 1.47 on the same loop; neither was adopted, since
  safe code meets the bound and the embedded copy cannot use `unsafe`.
- [Gains on .NET Framework rely on JIT behaviour of a runtime that no longer changes] → .NET Framework 4.8 is the last
  version, so the measurements stay valid.

## Migration Plan

None. No API or result changes; the netstandard2.0 package and Stringlets.Embedded pick it up on upgrade.

## Open Questions

- The exact equality cutoff (D3), settled by the sweep.
