# stringlet-benchmarks Specification

## Purpose

Defines the performance guarantees Stringlet must uphold and how they are verified and advertised: allocation guards in the test suite and reproducible side-by-side benchmarks against `string`, published in the README and `docs/benchmarks.md`.

## Requirements

### Requirement: Zero-allocation guarantees are enforced
The test suite SHALL assert that zero-copy operations (slicing, `Trim*`, indexer, `foreach`, `EnumerateSplit`, `EnumerateLines`, equality, `GetHashCode` on net6+, no-op `Replace`/`Pad*`/case conversions) allocate zero bytes on net8.0 and later, failing the build otherwise.

#### Scenario: Regression detected
- **WHEN** a change causes `Substring` on a Stringlet to allocate
- **THEN** the allocation-guard test fails

### Requirement: Side-by-side README benchmarks
A benchmark project SHALL compare identical code using `string` versus `Stringlet` (differing only in the type keyword) for three scenarios: word-frequency counting over Moby-Dick, CSV parsing, and log-line filtering. Each SHALL also include a variant using `EnumerateSplit`/`EnumerateLines`, and SHALL report mean time and allocated bytes.

#### Scenario: Identical code
- **WHEN** the `string` and `Stringlet` variants of a scenario are compared as source text
- **THEN** they differ only in the type keyword(s)

#### Scenario: Results produce identical output
- **WHEN** both variants of a scenario run on the same input
- **THEN** their computed results (counts, parsed records, filtered lines) are equal

### Requirement: Reproducible benchmark inputs
The Moby-Dick input SHALL be the public-domain Project Gutenberg text with the Gutenberg header and footer removed, committed to the repository. CSV and log inputs SHALL be generated deterministically from a fixed seed.

#### Scenario: Deterministic synthetic data
- **WHEN** the CSV generator runs twice
- **THEN** it produces byte-identical output

### Requirement: README publishes results
The README SHALL show a results table for the three scenarios (time and allocations for string, Stringlet, and the enumerator variant) and link to `docs/benchmarks.md`. `docs/benchmarks.md` SHALL hold every published benchmark table, the runtime and hardware used, a link to the benchmark source, and the command that runs the benchmarks.

#### Scenario: Headline results in the README
- **WHEN** a reader opens the README
- **THEN** they find the three scenarios' results near the top, with a link to `docs/benchmarks.md`

#### Scenario: Reader can reproduce
- **WHEN** a reader follows the instructions in `docs/benchmarks.md`
- **THEN** they can run the same benchmarks with one command

### Requirement: Per-character operations on .NET Framework stay close to string
On .NET Framework, using the netstandard2.0 build, `Stringlet.GetHashCode()`, ordinal equality with a `string`,
`Trim()` and `StringletDictionary<TValue>` lookups by slice SHALL each take at most 1.5 times as long as the same
operation on `string` (`GetHashCode`, `string.Equals`, `Trim`, `Dictionary<string, T>` lookup by a held `string`), over
the same tokens. Results SHALL NOT change.

#### Scenario: Hashing words of prose
- **WHEN** every word of the Moby-Dick input is hashed as a slice on .NET Framework 4.8, and again as a `string`
- **THEN** the slice hashes take at most 1.5 times as long as the `string` hashes, and equal them

#### Scenario: Dictionary lookups by slice
- **WHEN** every line of a source-code input is looked up by slice in a `StringletDictionary<int>` on .NET Framework
  4.8, and by a held `string` in a `Dictionary<string, int>` with the same keys
- **THEN** the slice lookups take at most 1.5 times as long, and find the same keys

#### Scenario: Trimming short tokens
- **WHEN** `Trim()` is called on every word slice of the Moby-Dick input on .NET Framework 4.8, and on the same words
  as strings
- **THEN** the slice trims take at most 1.5 times as long, and return the same characters

### Requirement: .NET Framework per-character benchmarks are published
The repository SHALL benchmark the operations named in "Per-character operations on .NET Framework stay close to
string" on .NET Framework 4.8 and on .NET 10, over words of the Moby-Dick input and lines of a committed source-code
input, next to their `string` counterparts. `docs/benchmarks.md` SHALL publish the results.

#### Scenario: Reader checks .NET Framework cost
- **WHEN** a reader looks up how slice hashing and dictionary lookups compare with `string` on .NET Framework
- **THEN** `docs/benchmarks.md` has a table with both runtimes, both inputs, and the `string` counterpart of each row
