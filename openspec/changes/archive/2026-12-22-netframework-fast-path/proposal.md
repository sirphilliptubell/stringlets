# Proposal

## Why

On the netstandard2.0 build running on .NET Framework, `ReadOnlySpan<char>` comes from the System.Memory package as a
"portable" span: every indexer read goes through an object reference, a byte offset and a bounds check, with none of
the JIT support it has on .NET Core. Code that reads a view one character at a time pays about twice what the same
loop pays over a `string`. Hashing, key equality and `Trim` do exactly that, so on .NET Framework
`StringletDictionary<TValue>` lookups take 1.7–1.9× as long as `Dictionary<string, T>` (they are at parity on
.NET 10), and `Stringlet.Trim()` on short tokens takes 1.9× as long as `string.Trim()`.

This came up while prototyping Stringlet in a real library (DiffPlex): allocations fell 55–81% on .NET Framework, but
run time often rose, because of these per-character costs. A `Stringlet` always holds its `string`, and the string
indexer is fast on .NET Framework, so the same loops can read the string instead, in safe code. Measured on the same
data, that brings hashing level with the runtime's native `string.GetHashCode()` (910 → 421 µs over 66k words,
665 → 394 µs over 14k lines) and `Trim` level with `string.Trim()` (444 → 250 µs over words).

## What Changes

- On the netstandard2.0 build, these read the view's underlying string through the string indexer instead of a span,
  when they have a `Stringlet` (span overloads keep the span path):
  - `StringletDictionary<TValue>`: the fast ordinal and ignore-case hashes, and key equality.
  - `Stringlet.GetHashCode()` (and so `StringletComparer.Ordinal` and `Dictionary<Stringlet, T>`): the .NET Framework
    legacy hash ports.
  - `StringletPool`: its seeded hash and its equality.
  - `Trim()`, `TrimStart()`, `TrimEnd()` and their `char` and `char[]` forms.
- Key equality compares character by character through the indexer below a length cutoff (about 16 characters, set
  by measurement) and keeps span `SequenceEqual` above it, where the span version compares several characters at once.
- Other per-character span loops in the netstandard2.0 build (whitespace checks in `IsNullOrWhiteSpace`-style members
  and `Split` with no separators, the split position scans) are measured and converted where it helps.
- A benchmark class covering these operations runs on .NET Framework 4.8 next to their `string` counterparts, and
  `docs/benchmarks.md` publishes it.
- No result changes on any runtime: hashes keep their values (they must still equal the runtime's own where specified,
  or stay consistent with equality), and comparisons, trims and splits return what they return today.
- No unsafe code: `AllowUnsafeBlocks` stays false, so Stringlets.Embedded consumers need no new settings.
- net6.0 and later builds are not touched.
- Out of scope: P/Invoke into the runtime or the OS (the runtime's string hash is an internal call that cannot be
  imported, and the transition costs more than hashing a short key); culture-sensitive operations; members that already
  call a `string` method.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `stringlet-benchmarks`: adds a requirement that the per-character operations above are benchmarked on .NET Framework
  against `string`, stay within a stated factor of it, and are published.

## Impact

- Code: `src/Stringlet/Internal/DictionaryHashing.cs`, `Internal/StringletHashing.cs`, `StringletDictionary.cs`,
  `StringletPool.cs`, `Stringlet.Transform.cs`, and whichever audited loops are converted. All changes sit behind
  `#if !NET6_0_OR_GREATER`.
- Tests: hash-equivalence tests between the span and string paths, and the existing suites on net48 and on the
  netstandard2.0 build under net10.0.
- Benchmarks: a new .NET Framework benchmark class in `benchmarks/Stringlet.Benchmarks`.
- Docs: `docs/benchmarks.md`, and `docs/platform-notes.md` if the published .NET Framework numbers change.
- Public API: none. Embedded consumers get the change with no new requirements.
