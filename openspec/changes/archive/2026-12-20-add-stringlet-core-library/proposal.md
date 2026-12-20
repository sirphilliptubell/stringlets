# Proposal

## Why

Operating on large strings in .NET (whole files, logs, CSV) forces a choice between `string` APIs that allocate a new string for every `Substring`/`Split`/`Trim`, and `ReadOnlySpan<char>`, which allocates nothing but is stack-only (no fields, collections, dictionary keys, async, LINQ) and has a different API. `Stringlet` closes that gap: a heap-storable, zero-copy view over a string with a `string`-shaped API, so existing code can switch `string` to `Stringlet` and mostly still compile, while allocating far less.

## What Changes

- New NuGet package **`Stringlet`** (ID verified unused on nuget.org) targeting `netstandard2.0`, `net6.0`, `net8.0`, `net10.0`, `net11.0`.
- New `readonly struct Stringlet` in namespace **`Stringlets`**. A `build/Stringlet.targets` adds `<Using Include="Stringlets" />` so C# 10+ consumers need no `using`.
- Representation: `string` + start + length (16 bytes). Exposes `OriginalString`, `Start`, `Length`, `IsNull`, `IsWholeString`, `AsSpan()`, `AsMemory()`, `Slice()`.
- Conversions: implicit `string → Stringlet`, **explicit** `Stringlet → string` (allocates only for partial slices), implicit `Stringlet → ReadOnlySpan<char>`.
- Mirrors essentially the full .NET 10 `System.String` instance and static surface on every target (minus `Intern`, `IsInterned`, `Copy`, `Clone`, `IConvertible`/`GetTypeCode`). String members added in .NET 11 are also provided, on every target where their parameter types exist (`Rune` overloads on net6+). Slicing operations are zero-copy. Operations that must create characters return a `Stringlet` over a new string, returning `this` when nothing changes.
- Exact behavioral fidelity with `string`, including culture-sensitive defaults (`StartsWith(string)`, `IndexOf(string)`, `CompareTo`, `ToUpper()`…).
- `Split` returns `Stringlet[]`. Zero-allocation `EnumerateSplit(...)` and `EnumerateLines()` struct enumerators are added.
- Content-based ordinal equality; `GetHashCode()` equals `string.GetHashCode()` for the same content on every runtime; `StringletComparer` (Ordinal, OrdinalIgnoreCase, culture variants), with `IAlternateEqualityComparer<string, Stringlet>` on net9+ targets.
- `null` preserved as a distinct state (`default(Stringlet)`); instance members on null behave as empty instead of throwing.
- Indexer, C# range support via `Slice`, `IEnumerable<char>` plus a non-boxing struct `GetEnumerator()`.
- `Detach()` / `Detach(int retainedThreshold)` to release a large source string, plus a debugger display showing slice-vs-source size.
- `IFormattable`/`ISpanFormattable` (net6+), and a `System.Text.Json` converter (net6+).
- A bundled Roslyn analyzer and code fix: `STRINGLET001` flags a Stringlet boxed into an `object` parameter where a `ReadOnlySpan<char>` overload exists, and a fix inserts `.AsSpan()`, also for the compiler's ambiguity error (CS0121) on calls like `sb.Append(s)`.
- Test suite (TUnit + CsCheck differential tests against `string`, allocation-guard tests, .NET Framework 4.8 run), compile-test project for overload ambiguity, BenchmarkDotNet project with README showcase benchmarks (Moby-Dick word frequency, synthetic CSV parsing, synthetic log filtering).
- GitHub Actions CI and tag-triggered NuGet Trusted Publishing; MinVer versioning starting at 0.1.0.

## Capabilities

### New Capabilities
- `stringlet-core`: representation, construction, null semantics, conversions, indexing/ranges, character enumeration, `Detach`, debugger display.
- `stringlet-string-api`: the mirrored `System.String` API surface (instance and static), fidelity rules, allocation-avoidance rules, `Split` and the streaming enumerators.
- `stringlet-equality`: equality operators, hashing parity with `string`, ordering, `StringletComparer`, alternate-lookup support.
- `stringlet-interop`: formatting/interpolation, `System.Text.Json` serialization, BCL span-overload compatibility.
- `stringlet-packaging`: target frameworks, namespace + auto global using, package metadata, CI and publishing.
- `stringlet-benchmarks`: performance guarantees (zero-allocation assertions) and the README comparison benchmarks.

### Modified Capabilities
- None (greenfield repository).

## Impact

- New code only: `src/Stringlet`, `src/Stringlet.Analyzers`, `tests/Stringlet.Analyzers.Tests`, `tests/Stringlet.Tests`, `tests/Stringlet.CompileTests`, `benchmarks/Stringlet.Benchmarks`, `Stringlet.slnx`, `.github/workflows/*`, `README.md`.
- Dependencies (netstandard2.0 only): `System.Memory`, plus small polyfill packages as needed (`Microsoft.Bcl.HashCode`, `System.Runtime.CompilerServices.Unsafe`). `System.Text.Json` is used only on net6+ where it is in-box.
- Committed asset: public-domain Moby-Dick text (Project Gutenberg header/footer stripped) for benchmarks.
- Publishing requires configuring NuGet Trusted Publishing for the GitHub repository.
