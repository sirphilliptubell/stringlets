# Tasks

## 1. Pool

- [x] 1.1 Add `src/Stringlet/StringletPool.cs` with the D4 surface and the D2 table (open addressing, stored hash,
  power-of-two capacity, resize at 75% load). The constructor rejects anything but Ordinal and OrdinalIgnoreCase with
  `ArgumentException`, and a negative capacity with `ArgumentOutOfRangeException`. Verify: builds for every target.
- [x] 1.2 Implement the D3 hashing: the runtime span hashes on net6+, delegates to them in the netstandard2.0 build when
  the runtime has them, and a per-pool seeded multiply-xor hash otherwise (upper-casing each character with
  `char.ToUpperInvariant` for OrdinalIgnoreCase). Equality uses `SequenceEqual`, or `MemoryExtensions.Equals` with
  OrdinalIgnoreCase. Verify: builds for every target.
- [x] 1.3 Implement D5 and D6: whole strings stored as-is, slices and spans copied, and empty, null-state and null
  values returning `string.Empty` without being stored. Write XML docs stating that the pool has no size limit and is
  not thread-safe. Verify: builds with no CS1591 warnings.

## 2. Set lookups

- [x] 2.1 Add `TryGetValue(this HashSet<string>, Stringlet, out string)` (net6+) and
  `TryGetValue(this FrozenSet<string>, Stringlet, out string)` (net8+) to `StringletCollectionExtensions`, following D7
  and the `Contains` overloads next to them, and update the class summary. Verify: builds for every target.

## 3. Public API and embedding

- [x] 3.1 Append the new API to `PublicAPI.Unshipped.txt` for every target. netstandard2.0 gets the pool only.
  Verify: no RS0016 or RS0017 warnings in a Release build.
- [x] 3.2 Add `StringletPool` to the generator tests' expected public types. Verify: Stringlet.Analyzers.Tests and
  Stringlet.Embedded.IntegrationTests pass.

## 4. Tests

- [x] 4.1 Add `StringletPoolTests` with an example for every `string-pooling` scenario, including the
  `GetOrAdd("literal")` binding and the rejected constructor values. Verify: pass on net48, net8.0, net10.0 and net11.0.
- [x] 4.2 Add CsCheck properties comparing the pool with a `HashSet<string>` (Ordinal and OrdinalIgnoreCase): random
  sequences of slices, spans and strings over an alphabet with ASCII letters, non-ASCII letters (`é`, `É`, `ß`, `ǅ`,
  `İ`), and surrogate pairs. Grow past the initial capacity and call `Clear()` in between. Every result is the
  instance the set holds and `Count` matches. Verify: pass on every test target and in Stringlet.Tests.NetStandard.
- [x] 4.3 Add allocation tests: a `GetOrAdd` and `TryGetValue` hit on a slice allocates nothing. Verify: pass on net8.0+
  targets.
- [x] 4.4 Add `TryGetValue` tests to `StringCollectionLookupTests` for each spec scenario (slice, comparer instance,
  missing item, null state, null set, binding), extend the existing properties to check that `TryGetValue` returns the
  same instance as a `ToString()` lookup, and add a .NET 10 allocation test for a slice. Verify: pass on every test
  target.

## 5. Benchmarks and documentation

- [x] 5.1 Add `StringletPoolBenchmarks`: `ToString()` each time, `StringletPool.GetOrAdd`, and a `HashSet<string>`
  alternate lookup, with 50 and 5,000 distinct tokens. Run with the medium job on .NET 10. Verify: the pool's time is
  within 15% of the alternate lookup and it allocates nothing; otherwise pause and report.
- [x] 5.2 Add a README "String pooling" section, with a table-of-contents entry. Include an example, the
  slower-than-allocating trade-off, when to use the pool, the limits (no size limit, not thread-safe), the benchmark
  table, and a pointer to CommunityToolkit's `StringPool` for bounded thread-safe pooling. Add set `TryGetValue` to the
  collection-lookup section, with the targets it exists on. Verify: ReadmeSnippetTests pass.
- [x] 5.3 Run the full Release test suite and `openspec validate add-stringlet-pool --strict`. Verify: all pass.

## Workflow follow-up

- Commit, archive with spec sync, and push only when the user asks.
