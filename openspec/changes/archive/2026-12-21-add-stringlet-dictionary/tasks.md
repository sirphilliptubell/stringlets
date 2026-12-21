# Tasks

## 1. Hashing

- [x] 1.1 Add `Internal/SipHash.cs`: SipHash with the round counts as parameters (1-3 used), with a 128-bit key from `RandomNumberGenerator` drawn once per process. It must hash a `ReadOnlySpan<char>` as UTF-16 bytes without allocating. Verify: a test checks the 2-4 configuration against the reference's 64 published vectors.
- [x] 1.2 Add `Internal/DictionaryHashing.cs`: the fast non-randomized ordinal and ignore-case hashes (D2, slice-safe odd tail, non-ASCII ignore-case path that upper-cases with the equality's casing) and the randomized hashes per target (D3), plus the matching equality per target. Verify: unit tests show that equal keys under each comparison give equal hashes, for ASCII, `ı`/`i`, `ſ`/`s`, Kelvin/`k` and surrogate pairs, on net48, net8, net10, net11 and the netstandard2.0 build.

## 2. Dictionary

- [x] 2.1 Add `StringletDictionary.cs`, ported from dotnet/runtime `Dictionary<TKey, TValue>` (MIT, credited): buckets/entries, free list, primes with `FastMod`, `TryInsert` with the collision count and the switch to randomized hashing (D5), `Remove`, `Clear`, `EnsureCapacity`, `TrimExcess`, version-checked struct enumerator, `KeyCollection`, `ValueCollection`, the `IDictionary<,>`/`IReadOnlyDictionary<,>`/`ICollection<KeyValuePair<,>>` implementations, and a debugger type proxy. Verify: the library builds without warnings on all five targets.
- [x] 2.2 Add the API from D6: constructors and their validation, `ComparisonType`, span `TryGetValue`/`ContainsKey`, `TryGetKey`, null-state keys throw `ArgumentNullException`, and detach on insert only (D7). Add XML docs saying the type is not thread-safe and describing the flooding protection. Verify: `PublicAPI.Unshipped.txt` is updated for all five targets, and the build has no RS0016/RS0017.
- [x] 2.3 Add an internal test seam that substitutes the fast hash (D5). Verify: it is used only by the tests in 3.3.

## 3. Tests

- [x] 3.1 `StringletDictionaryTests`: one test per spec scenario (add/lookup slice, duplicate `Add`, `TryAdd`, missing-key indexer, modification during enumeration, ignore case, unsupported comparison, null-state and empty keys, span lookup, `TryGetKey`, detach scenarios, negative threshold). Verify: the tests pass on all test targets and the netstandard2.0 test project.
- [x] 3.2 Differential test (CsCheck, ≥10,000 sequences): random operation sequences with slice keys from an alphabet with case pairs and the 1.2 special characters, applied to `StringletDictionary<int>` and `Dictionary<string, int>` with the matching comparer, comparing every result, exception type, `Count` and final entries. Run for both comparisons. Verify: it passes on net48, net8, net10, net11 and the netstandard2.0 build, and it fails when the ignore-case slow path is deliberately broken (mutation check, then restore).
- [x] 3.3 Flooding test: through the seam, add more than 100 keys with one fast hash and assert the dictionary switched, and that every key is still found and removed. Repeat the 3.2 differential with the seam forcing early switches. Verify: it passes on all targets.
- [x] 3.4 Allocation tests (net8+, and the netstandard2.0 project on net10): lookups by slice and span (hit and miss), `ContainsKey`, `Remove`, setting an existing key, `TryGetKey` and `foreach` allocate 0 bytes. Verify: the tests pass.

## 4. Benchmarks and documentation

- [x] 4.1 Extend `StringCollectionLookupBenchmarks` with `StringletDictionary` lookups (8 and 32 chars, ordinal and ignore case). Run on net10.0 into `artifacts/benchmarks-dictionary`. Verify: `StringletDictionary` is within delegation overhead of the held `GetAlternateLookup` and faster than `Dictionary<Stringlet, int>` at 32 chars, with 0 B allocated. Otherwise investigate, or document the gap and its cause (ADR 0002).
- [x] 4.2 README: add a `StringletDictionary<TValue>` section with a compiled ```csharp example, the detach option and the flooding protection. Add it to the lookup-choice table (recommended for .NET 8 and earlier, .NET Framework and netstandard2.0), the benchmark table, the "Additions" table, the TOC, and a note under "Memory retention". Verify: `ReadmeSnippetTests` pass.
- [x] 4.3 to-do.md: add a status line to item 5 naming this change, and add an item to replace `StringletPool`'s netstandard2.0 multiply-xor hash with SipHash. Verify: the file shows both.

## 5. Verification

- [x] 5.1 Run the full Release test suite (`dotnet test -c Release`) and `openspec validate add-stringlet-dictionary --strict`. Verify: both pass.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
