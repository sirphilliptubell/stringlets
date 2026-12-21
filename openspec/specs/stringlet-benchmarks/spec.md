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
