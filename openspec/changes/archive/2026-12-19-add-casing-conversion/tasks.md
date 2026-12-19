# Tasks

## 1. Casing enum and conversion core

- [x] 1.1 Add `src/Stringlet/Casing.cs` (public byte enum, seven members, XML docs warning that `Upper`/`Lower` are culture-sensitive) and add it to every `PublicAPI.Unshipped.txt`; verify the build is clean with the PublicAPI analyzer and a reflection test asserts byte underlying type, no `[Flags]`, and the seven members
- [x] 1.2 Add internal `CasingCore` with `Validate`, `ResolveTextInfo`, `IndexOfFirstChange` and `Convert` per design D2/D3 (net6+ span casing, vectorized/scalar ASCII, netstandard2.0 per-char path with the surrogate fallback; `NET8_0_OR_GREATER` guards); verify with unit tests that for every BMP char and for random strings including surrogate pairs, `Convert` matches the BCL `string` method for each casing and `IndexOfFirstChange` never reports -1 when the BCL result differs, run on all test target frameworks

## 2. Stringlet members

- [x] 2.1 Implement `Stringlet.ToString(Casing)` (validate, scan, `string.Create` or the netstandard2.0 `MemoryMarshal.AsMemory` fill, return `ToString()` when nothing changes); verify tests for every spec scenario in casing-conversion (slice, unchanged whole string returns same reference, null state, `Unchanged` equals `ToString()`, tr-TR `Upper`, ASCII leaves non-ASCII, undefined value throws with `ParamName` "casing")
- [x] 2.2 Implement `Stringlet.CopyTo(Span<char>, Casing)` and `TryCopyTo(Span<char>, Casing)`; verify tests for conversion, untouched tail, short-destination exception and false result with an unmodified buffer
- [x] 2.3 Add allocation tests: `ToString(Casing)` on a slice allocates exactly one string, an unchanged whole-string view and `CopyTo`/`TryCopyTo` allocate nothing; add a test that `Unsafe.SizeOf<Stringlet>()` is 16; verify they pass
- [x] 2.4 Add a CsCheck property test that `ToString(casing)` equals the BCL conversion of `ToString()` for random views and all casing values; verify it passes on every test target framework

## 3. StringletBuilder

- [x] 3.1 Add `Append(Stringlet, Casing)`, `Append(string?, Casing)` (Unchanged → existing `Append`; otherwise convert via `GetAppendSpan`/`CommitAppend`) and `Insert(int, Stringlet, Casing)`, `Insert(int, string?, Casing)` (via `BeginInsert`/`EndInsert`), with PublicAPI entries; verify unit tests for the Append/Insert scenarios, null values, undefined casing, and the culture-change-after-append scenario
- [x] 3.2 Extend `BuilderFidelityTests` model operations with casing appends and inserts (the `StringBuilder` model gets the BCL-converted value); verify the CsCheck fidelity run passes, including indexer, `Equals`, `CopyTo`, `GetChunks`, `Replace` and `ToStringlet` checks
- [x] 3.3 Add allocation tests: `Append(long, Casing.Unchanged)` stays zero-copy and allocation-free; casing appends on a cleared, warmed-up builder allocate nothing; verify they pass

## 4. ValueStringletBuilder

- [x] 4.1 Add the same four overloads (void-returning, convert into `_chars[_pos..]` or the `OpenGap` slot); verify unit tests mirroring 3.1 and a fidelity-test run that includes the new operations
- [x] 4.2 Add allocation tests for stackalloc-backed casing appends (zero allocations); verify they pass

## 5. Overloads, surface and embedding

- [x] 5.1 Add overload tests: `Insert(0, "ab", 0)` and `Insert(0, stringlet, 0)` bind to the `int count` overloads; `Append(s, 0)` binds to the casing overload and behaves like `Append(s)`; verify they pass and update `BuilderSurfaceTests` for the new members
- [x] 5.2 Build the embedded generator fixtures (including the netstandard2.1 OwnPolyfills fixture) with the new sources; verify the GeneratorTests pass with no missing-API errors

## 6. Benchmarks and docs

- [x] 6.1 Add `CasingBenchmarks` (`ToString(Casing.UpperInvariant)` vs `ToUpperInvariant().ToString()` vs `string.ToUpperInvariant()` for short/medium/long, slice and whole, mostly-ASCII and mixed text; `UpperAscii` vs `UpperInvariant`) and builder casing benchmarks vs `StringBuilder.Append(s.ToUpperInvariant())`; verify they run and record results
- [x] 6.2 Document `Casing` in the README (a "Casing" section with examples for `ToString(Casing)`, `CopyTo` and builder appends, the culture note, benchmark tables, and the trade-off that cased long pieces are copied); verify the README snippet test passes
- [x] 6.3 Run the full solution test suite and `openspec validate add-casing-conversion --strict`; verify both pass

## Workflow follow-up

- Commit only after the user approves.
- Archive the change and sync its specs (`casing-conversion` new spec, `stringlet-builder` additions) after review.
