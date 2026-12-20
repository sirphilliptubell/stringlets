# Tasks

## 1. Extension methods

- [x] 1.1 Add `StringletCollectionExtensions` with the dictionary methods (`TryGetValue`, `ContainsKey`, both
  `GetValueOrDefault`) for `Dictionary`, `ConcurrentDictionary`, `IReadOnlyDictionary` and, in net8.0 and later
  builds, `FrozenDictionary`, following design D3 and D4. Verify: the solution builds for every target framework.
- [x] 1.2 Add `Contains(Stringlet)` for `HashSet<string>`, plus `FrozenSet<string>` (net8.0 and later builds) and
  `IReadOnlySet<string>` (net6.0 and later builds). Verify: builds for every target framework.
- [x] 1.3 Add the new API to `PublicAPI.Unshipped.txt` for every target framework, appended at the end. Verify: no
  RS0016 or RS0017 warnings in a Release build.
- [x] 1.4 Add the new class to the expected public types in `GeneratorTests.PublicModeKeepsPackageAccessibility`.
  Verify: Stringlet.Analyzers.Tests and Stringlet.Embedded.IntegrationTests pass.

## 2. Tests

- [x] 2.1 Add `StringCollectionLookupTests`, comparing every method against the matching `key.ToString()` lookup.
  Cover slices and whole strings, empty keys, missing keys, every collection type, and comparers: default, `Ordinal`,
  `OrdinalIgnoreCase`, invariant and `tr-TR` culture, and a custom comparer. Include CsCheck random keys and
  `SortedDictionary`, `ReadOnlyDictionary` and `ImmutableDictionary` through the interface. Verify: passes on net48,
  net8.0, net10.0 and net11.0.
- [x] 2.2 Add null-argument tests: a null-state key behaves like a null string (dictionaries throw
  `ArgumentNullException`, a set holding null finds it), and a null collection throws `ArgumentNullException`. Verify:
  pass on every test target.
- [x] 2.3 Add allocation tests: slices on .NET 10 and later, through concrete types and the interfaces, and whole
  strings on every target. Verify: pass in Release.
- [x] 2.4 Add binding tests showing that `set.Contains`, `dict.ContainsKey`, `dict.TryGetValue` and
  `dict.GetValueOrDefault` with a Stringlet bind to the new methods with `System.Linq` in scope, and that calls on
  `SortedDictionary` and `SortedSet` compile. Verify: pass.

## 3. Benchmarks and docs

- [x] 3.1 Add `StringCollectionLookupBenchmarks`: `dict[s.ToString()]`, the extension method, a held
  `AlternateLookup<ReadOnlySpan<char>>`, `Dictionary<Stringlet, T>`, and the extension through
  `IReadOnlyDictionary`, using 8- and 32-character keys. Verify: runs and produces results on .NET 10.
- [x] 3.2 Record the per-call overhead and a verdict on `StringletLookup<TValue>` in design.md under "Measured
  performance". Verify: the section is filled in.
- [x] 3.3 Extend the README's "Equality, hashing and dictionaries" section with the extension methods, the allocation
  rules by target, when to prefer `Dictionary<Stringlet, T>`, and a benchmark table. Verify: the README renders and
  its examples match the tests.
- [x] 3.4 Run the full solution test suite in Release and `openspec validate add-stringlet-key-lookups --strict`.
  Verify: everything passes.
